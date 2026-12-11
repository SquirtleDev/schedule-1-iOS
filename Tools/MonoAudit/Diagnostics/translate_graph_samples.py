"""Privately test one vertex and fragment DXBC stage per selected original shader."""
import argparse
from collections import Counter, defaultdict
import json
import os
from pathlib import Path
import re
import struct
import subprocess

from UnityPy import load
from UnityPy.enums import ShaderCompilerPlatform
from UnityPy.helpers.CompressionHelper import decompress_lz4

from shader_parameter_blob import read_variant_parameters


def segments_by_platform(shader):
    data = bytes(shader.compressedBlob)
    for offsets, stored, raw in zip(shader.offsets, shader.compressedLengths, shader.decompressedLengths):
        yield [decompress_lz4(data[offset:offset + count], size) if count and size else b""
               for offset, count, size in zip(offsets, stored, raw)]


def dxbc_programs(shader):
    for segments in segments_by_platform(shader):
        for segment in segments:
            for match in re.finditer(b"DXBC", segment):
                begin = match.start()
                if begin + 32 > len(segment):
                    continue
                version, length, count = struct.unpack_from("<III", segment, begin + 20)
                table_end = 32 + 4 * count
                if version != 1 or not count or count > 100 or not table_end <= length <= len(segment) - begin:
                    continue
                chunks = struct.unpack_from(f"<{count}I", segment, begin + 32)
                for offset in chunks:
                    if offset < table_end or offset + 12 > length:
                        continue
                    kind = segment[begin + offset:begin + offset + 4]
                    if kind not in (b"SHDR", b"SHEX"):
                        continue
                    stage = struct.unpack_from("<I", segment, begin + offset + 8)[0] >> 16
                    yield stage, segment[begin:begin + length]
                    break


def stages(shader):
    found = {}
    for stage, code in dxbc_programs(shader):
        if stage in (0, 1):
            found.setdefault(stage, code)
        if len(found) == 2:
            break
    return found


def program_entries(segments):
    if not segments or len(segments[0]) < 4:
        return []
    table = segments[0]
    count = struct.unpack_from("<I", table)[0]
    if 4 + 12 * count > len(table):
        raise ValueError("Unexpected Unity shader program table layout.")
    return list(struct.iter_unpack("<III", table[4:4 + 12 * count]))


def audit_parameter_blobs(shader):
    if list(shader.platforms) != [ShaderCompilerPlatform.kShaderCompPlatformD3D11]:
        raise ValueError("Expected one Windows D3D11 shader program table.")
    segments, = segments_by_platform(shader)
    entries = program_entries(segments)
    indices = {
        index
        for subshader in shader.m_ParsedForm.m_SubShaders
        for shader_pass in subshader.m_Passes
        for program in (shader_pass.progVertex, shader_pass.progFragment)
        for group in program.m_ParameterBlobIndices or ()
        for index in group
    }
    counters = Counter(distinctParameterBlobs=len(indices))
    for index in indices:
        if not 0 <= index < len(entries):
            raise ValueError("Shader parameter index is outside the program table.")
        start, size, segment = entries[index]
        if segment >= len(segments) or start + size > len(segments[segment]):
            raise ValueError("Shader parameter blob is outside its segment.")
        try:
            result = read_variant_parameters(segments[segment][start:start + size])
        except ValueError:
            counters["unsupportedParameterBlobs"] += 1
        else:
            counters["decodedParameterBlobs"] += 1
            counters["parameterBlobsWithStructs"] += any(
                buffer["structures"] for buffer in result["buffers"]
            )
    return counters


def unity_bindings(shader, bytecode, stage):
    """Match a DXBC sample to original Unity pass, keyword and binding data."""
    if list(shader.platforms) != [ShaderCompilerPlatform.kShaderCompPlatformD3D11]:
        raise ValueError("Expected one Windows D3D11 shader program table.")
    found = []
    stage_name = {0: "Fragment", 1: "Vertex"}[stage]
    for platform, segments in enumerate(segments_by_platform(shader)):
        matching = set()
        entries = program_entries(segments)
        for index, (start, size, segment) in enumerate(entries):
            if segment < len(segments) and start + size <= len(segments[segment]):
                if bytecode in segments[segment][start:start + size]:
                    matching.add(index)
        for sub, subshader in enumerate(shader.m_ParsedForm.m_SubShaders):
            for pass_index, shader_pass in enumerate(subshader.m_Passes):
                indexed_names = {index: name for name, index in shader_pass.m_NameIndices}
                program = getattr(shader_pass, "prog" + stage_name)
                variants = [(variant, None) for variant in program.m_SubPrograms]
                parameter_groups = program.m_ParameterBlobIndices or []
                for group_index, group in enumerate(program.m_PlayerSubPrograms or []):
                    indices = parameter_groups[group_index] if group_index < len(parameter_groups) else []
                    variants.extend((variant, indices[i] if i < len(indices) else None)
                                    for i, variant in enumerate(group))
                for variant, param_index in variants:
                    if variant.m_BlobIndex not in matching:
                        continue
                    params = getattr(variant, "m_Parameters", None) or program.m_CommonParameters
                    bindings = {}
                    for kind in ("m_ConstantBufferBindings", "m_ConstantBuffers", "m_TextureParams", "m_Samplers"):
                        bindings[kind] = []
                        for item in (getattr(params, kind, None) or []):
                            entry = {
                                "name": indexed_names.get(getattr(item, "m_NameIndex", None)),
                                "slot": getattr(item, "m_Index", getattr(item, "bindPoint", None)),
                            }
                            if kind == "m_TextureParams":
                                entry["samplerSlot"] = getattr(item, "m_SamplerIndex", None)
                            bindings[kind].append(entry)
                    record = {
                        "platform": platform, "subshader": sub, "pass": pass_index,
                        "stage": stage_name, "program": variant.m_BlobIndex,
                        "keywords": getattr(variant, "m_KeywordIndices", None),
                        "unityBindings": bindings,
                    }
                    if param_index is not None and 0 <= param_index < len(entries):
                        start, size, segment = entries[param_index]
                        if segment < len(segments) and start + size <= len(segments[segment]):
                            record["variantParameterBlob"] = {
                                "index": param_index, "segment": segment, "offset": start, "size": size
                            }
                            try:
                                record["variantParameters"] = read_variant_parameters(
                                    segments[segment][start:start + size]
                                )
                            except ValueError:
                                record["variantParametersUnsupported"] = True
                    found.append(record)
    return found


def original_menu_graphs(data_root, inventory, menu_audit):
    menu = json.loads(menu_audit.read_text())["privateShaderCounts"]
    wanted = {name for name in menu if name.startswith("Shader Graphs/")}
    matching = defaultdict(set)
    for shader in json.loads(inventory.read_text()):
        if shader["name"] in wanted:
            matching[shader["file"]].add(shader["pathId"])
    if sum(map(len, matching.values())) != len(wanted) or not wanted:
        raise ValueError("The input inventory does not identify each original menu graph uniquely.")
    for asset_file, ids in matching.items():
        filename = data_root / asset_file
        if filename.resolve().parent != data_root.resolve():
            raise ValueError("Unexpected shader data path.")
        assets = load(str(filename))
        found = set()
        for entry in assets.objects:
            if entry.path_id in ids and entry.type.name == "Shader":
                found.add(entry.path_id)
                yield entry.read()
        if found != ids:
            raise ValueError("A selected original shader was not found in its serialized file.")


def private_output(directory):
    directory = directory.resolve()
    if any((parent / ".git").exists() for parent in (directory, *directory.parents)):
        raise ValueError("Keep original and translated shader programs outside Git.")
    directory.mkdir(mode=0o700)
    return directory


def translate(data_root, inventory, menu_audit, output, compiler, cross, audit_all_parameters=False):
    output = private_output(output)
    counters = Counter()
    for index, shader in enumerate(original_menu_graphs(data_root, inventory, menu_audit), 1):
        counters["originalGraphs"] = index
        if audit_all_parameters:
            counters.update(audit_parameter_blobs(shader))
        for stage, program in stages(shader).items():
            counters["sampled"] += 1
            stem = output / f"{index}-{stage}"
            dxbc = stem.with_suffix(".dxbc")
            dxbc.write_bytes(program)
            bindings = unity_bindings(shader, program, stage)
            if bindings:
                counters["unityBoundSamples"] += 1
                stem.with_suffix(".bindings.json").write_text(json.dumps(bindings, indent=2) + "\n")
            if any("variantParameters" in record for record in bindings):
                counters["variantParameterSamples"] += 1
            spirv = stem.with_suffix(".spv")
            if not run([compiler, "-x", "dxbc-tpf", "-b", "spirv-binary", "-o", spirv, dxbc],
                       stem.with_suffix(".dxbc.log")):
                continue
            if not spirv.is_file() or spirv.read_bytes()[:4] != b"\x03\x02\x23\x07":
                continue
            counters["spirv"] += 1
            for suffix, args in ((".metal", ("--msl", "--msl-ios")), (".hlsl", ("--hlsl", "--shader-model", "50"))):
                target = stem.with_suffix(suffix)
                if run([cross, spirv, *args, "--output", target], stem.with_suffix(suffix + ".log")):
                    if target.is_file() and target.stat().st_size:
                        counters[suffix[1:]] += 1
    result = dict(counters)
    (output / "result.json").write_text(json.dumps(result, indent=2) + "\n")
    return result, result["originalGraphs"] * 2


def run(command, log):
    with log.open("wb") as stream:
        return subprocess.run(command, stdout=stream, stderr=subprocess.STDOUT, timeout=60).returncode == 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_data", type=Path)
    parser.add_argument("shader_inventory", type=Path)
    parser.add_argument("menu_shader_audit", type=Path)
    parser.add_argument("private_output", type=Path)
    parser.add_argument("--compiler", default="vkd3d-compiler")
    parser.add_argument("--cross", default="spirv-cross")
    parser.add_argument("--audit-all-parameter-blobs", action="store_true")
    args = parser.parse_args()
    os.umask(0o077)
    results, expected = translate(args.game_data, args.shader_inventory, args.menu_shader_audit,
                                  args.private_output, args.compiler, args.cross,
                                  args.audit_all_parameter_blobs)
    print(json.dumps(results, sort_keys=True))
    required = ("sampled", "unityBoundSamples", "spirv", "metal", "hlsl")
    complete = all(results.get(stage) == expected for stage in required)
    if args.audit_all_parameter_blobs:
        complete = complete and results.get("distinctParameterBlobs", 0) > 0
        complete = complete and results.get("unsupportedParameterBlobs", 0) == 0
    raise SystemExit(0 if complete else 1)
