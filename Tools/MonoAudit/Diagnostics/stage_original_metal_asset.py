"""Build a private Metal-only copy of an original Unity shader's serialized asset."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import struct

from UnityPy import load
from UnityPy.enums import ShaderCompilerPlatform
from UnityPy.helpers.CompressionHelper import compress_lz4

from audit_stock_metal_container import source_record
from metal_stage_metadata import channel_trailer, name_bytes
from shader_parameter_blob import read_variant_parameters
from translate_graph_samples import private_output, program_entries, segments_by_platform


def words(*values):
    return struct.pack(f"<{len(values)}I", *values)


def decode_program_keywords(data):
    version, _, _, _, _, _, count = struct.unpack_from("<7I", data)
    if version != 202012090 or count > (len(data) - 28) // 4:
        raise ValueError("Unexpected Unity stage header or keyword count.")
    names = []
    offset = 28
    for _ in range(count):
        size, = struct.unpack_from("<I", data, offset)
        start = offset + 4
        offset = start + ((size + 3) & ~3)
        if offset > len(data):
            raise ValueError("A Unity stage keyword exceeds the program record.")
        names.append(data[start:start + size].decode("ascii"))
    return names


def encode_metal_program(stage, keywords, source):
    instanced = bool(re.search(r"\[\[\s*instance_id\b", source))
    if instanced and (stage != 23 or "STEREO_INSTANCING_ON" not in keywords):
        raise ValueError("Metal instancing metadata is unverified for this kind of stage.")
    payload = (words(0xF00DCAFE, 48, 6, 60, 0, 0, 0, 0, 0, 39 if instanced else 37, 0xFFFFFFFF, 0)
               + b"xlatMtlMain\0" + source.encode("utf-8"))
    return (words(202012090, stage, 0, 0, 0, 0, len(keywords))
            + b"".join(map(name_bytes, keywords)) + words(len(payload))
            + payload + b"\0" * (-len(payload) % 4) + channel_trailer(stage, source))


def verify_official_template(resources):
    stages = 0
    for obj in load(str(resources)).objects:
        if obj.type.name != "Shader":
            continue
        shader = obj.read()
        for platform, segments in zip(shader.platforms, segments_by_platform(shader)):
            if platform != ShaderCompilerPlatform.kShaderCompPlatformMetal:
                continue
            for offset, size, segment in program_entries(segments):
                raw = segments[segment][offset:offset + size]
                if b"metal_stdlib" not in raw:
                    continue
                stage, source, _ = source_record(raw)
                if encode_metal_program(stage, decode_program_keywords(raw), source) != raw:
                    raise ValueError("The encoder did not reproduce the official Unity program record.")
                stages += 1
    if not stages:
        raise ValueError("No official iOS Metal program records were found.")
    return stages


def only_shader(asset, shader_name):
    matches = [obj for obj in asset.objects if obj.type.name == "Shader"
               and getattr(obj.read().m_ParsedForm, "m_Name", None) == shader_name]
    if len(matches) != 1:
        raise ValueError("Expected one original shader object in the input asset.")
    return matches[0]


def stage_records(shader, programs):
    if list(shader.platforms) != [ShaderCompilerPlatform.kShaderCompPlatformD3D11]:
        raise ValueError("This stage only accepts an unmodified D3D11 shader.")
    mapping = {}
    for sub, index, stage, keywords, digest in json.loads((programs / "program-mapping.json").read_text()):
        key = sub, index, stage, tuple(keywords)
        if key in mapping or not re.fullmatch(r"[a-f0-9]{64}", digest):
            raise ValueError("The reflected program mapping is ambiguous.")
        mapping[key] = digest
    existing, = segments_by_platform(shader)
    table = program_entries(existing)
    packed = []
    indices = {}
    variants = 0

    def store(record):
        if record not in indices:
            indices[record] = len(packed)
            packed.append(record)
        return indices[record]

    for sub, subshader in enumerate(shader.m_ParsedForm.m_SubShaders):
        for index, shader_pass in enumerate(subshader.m_Passes):
            for stage, gpu_type in (("Vertex", 23), ("Fragment", 24)):
                program = getattr(shader_pass, "prog" + stage)
                if program.m_SubPrograms:
                    raise ValueError("Editor subprograms need a separate stage import path.")
                for group, params in zip(program.m_PlayerSubPrograms, program.m_ParameterBlobIndices, strict=True):
                    for i, variant in enumerate(group):
                        key = sub, index, stage, tuple(variant.m_KeywordIndices or ())
                        digest = mapping.pop(key)
                        reflected = (programs / (digest + ".dxbc")).read_bytes()
                        if hashlib.sha256(reflected).hexdigest() != digest:
                            raise ValueError("A reflected private stage does not match its fingerprint.")
                        source = (programs / (digest + ".metal")).read_text()
                        parameter_blob = (programs / (digest + ".parameters")).read_bytes()
                        read_variant_parameters(parameter_blob)
                        channel = (programs / (digest + ".channels")).read_bytes()
                        if channel != channel_trailer(gpu_type, source):
                            raise ValueError("The staged source and vertex channel table disagree.")
                        start, size, segment = table[variant.m_BlobIndex]
                        if segment != 0:
                            raise ValueError("Unexpected multi-segment original program.")
                        names = decode_program_keywords(existing[segment][start:start + size])
                        variant.m_BlobIndex = store(encode_metal_program(gpu_type, names, source))
                        variant.m_GpuProgramType = gpu_type
                        params[i] = store(parameter_blob)
                        variants += 1
                shared = program.m_CommonParameters
                for field in ("m_BufferParams", "m_ConstantBufferBindings", "m_ConstantBuffers", "m_MatrixParams",
                              "m_Samplers", "m_TextureParams", "m_UAVParams", "m_VectorParams"):
                    setattr(shared, field, [])

    if mapping or not variants:
        raise ValueError("Some original variant bindings were not included in the staged shader.")
    offsets = [words(len(packed))]
    position = 4 + 12 * len(packed)
    for record in packed:
        offsets.append(words(position, len(record), 0))
        position += len(record)
    raw = b"".join(offsets + packed)
    compressed = compress_lz4(raw)
    shader.platforms = [int(ShaderCompilerPlatform.kShaderCompPlatformMetal)]
    shader.offsets = [[0]]
    shader.compressedLengths = [[len(compressed)]]
    shader.decompressedLengths = [[len(raw)]]
    shader.compressedBlob = compressed
    return {"variants": variants, "tableRecords": len(packed)}


def read_back(asset, shader_name, path_id):
    replacement = only_shader(asset, shader_name)
    if replacement.path_id != path_id:
        raise ValueError("The staged shader's object ID changed.")
    shader = replacement.read()
    if list(shader.platforms) != [ShaderCompilerPlatform.kShaderCompPlatformMetal]:
        raise ValueError("The staged shader did not serialize its Metal platform.")
    segment, = segments_by_platform(shader)
    table = program_entries(segment)
    counts = Counter()
    for subshader in shader.m_ParsedForm.m_SubShaders:
        for shader_pass in subshader.m_Passes:
            for stage in ("Vertex", "Fragment"):
                program = getattr(shader_pass, "prog" + stage)
                for group, params in zip(program.m_PlayerSubPrograms, program.m_ParameterBlobIndices, strict=True):
                    for variant, parameter in zip(group, params, strict=True):
                        at, size, page = table[variant.m_BlobIndex]
                        kind, _, _ = source_record(segment[page][at:at + size])
                        if variant.m_GpuProgramType != kind:
                            raise ValueError("The staged program has an incompatible source stage.")
                        at, size, page = table[parameter]
                        read_variant_parameters(segment[page][at:at + size])
                        counts["readBackVariants"] += 1
    return dict(counts)


def run(args):
    baseline = verify_official_template(args.ios_default_resources)
    output = private_output(args.private_output)
    asset = load(str(args.serialized_asset))
    original = only_shader(asset, args.shader)
    shader = original.read()
    before = repr((shader.m_ParsedForm.m_PropInfo, [(sub.m_Tags, [item.m_State for item in sub.m_Passes])
                    for sub in shader.m_ParsedForm.m_SubShaders], shader.m_ParsedForm.m_KeywordNames))
    result = stage_records(shader, args.programs)
    shader.save()
    destination = output / args.serialized_asset.name
    destination.write_bytes(original.assets_file.save())
    written = load(str(destination))
    result.update(read_back(written, args.shader, original.path_id))
    converted = only_shader(written, args.shader).read()
    after = repr((converted.m_ParsedForm.m_PropInfo, [(sub.m_Tags, [item.m_State for item in sub.m_Passes])
                   for sub in converted.m_ParsedForm.m_SubShaders], converted.m_ParsedForm.m_KeywordNames))
    if before != after or result["variants"] != result["readBackVariants"]:
        raise ValueError("Original material properties, pass states, or variant coverage changed.")
    return {"officialRecordsRoundTripped": baseline, **result}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("ios_default_resources", type=Path)
    parser.add_argument("serialized_asset", type=Path)
    parser.add_argument("programs", type=Path)
    parser.add_argument("private_output", type=Path)
    parser.add_argument("--shader", required=True)
    os.umask(0o077)
    print(json.dumps(run(parser.parse_args()), sort_keys=True))
