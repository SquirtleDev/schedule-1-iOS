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
from UnityPy.helpers.CompressionHelper import decompress_lz4


def stages(shader):
    data = bytes(shader.compressedBlob)
    found = {}
    for offsets, stored, raw in zip(shader.offsets, shader.compressedLengths, shader.decompressedLengths):
        for offset, compressed_size, size in zip(offsets, stored, raw):
            if not compressed_size or not size:
                continue
            segment = decompress_lz4(data[offset:offset + compressed_size], size)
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
                    if stage in (0, 1):
                        found.setdefault(stage, segment[begin:begin + length])
                if len(found) == 2:
                    return found
    return found


def translate(data_root, inventory, menu_audit, output, compiler, cross):
    output = output.resolve()
    if any((parent / ".git").exists() for parent in (output, *output.parents)):
        raise ValueError("Keep original and translated shader programs outside Git.")
    menu = json.loads(menu_audit.read_text())["privateShaderCounts"]
    wanted = {name for name in menu if name.startswith("Shader Graphs/")}
    matching = defaultdict(set)
    for shader in json.loads(inventory.read_text()):
        if shader["name"] in wanted:
            matching[shader["file"]].add(shader["pathId"])
    if sum(map(len, matching.values())) != len(wanted) or not wanted:
        raise ValueError("The input inventory does not identify each original menu graph uniquely.")
    output.mkdir(mode=0o700)
    counters = Counter()
    index = 0
    for asset_file, ids in matching.items():
        filename = data_root / asset_file
        if filename.resolve().parent != data_root.resolve():
            raise ValueError("Unexpected shader data path.")
        assets = load(str(filename))
        for entry in assets.objects:
            if entry.path_id not in ids or entry.type.name != "Shader":
                continue
            index += 1
            for stage, program in stages(entry.read()).items():
                counters["sampled"] += 1
                stem = output / f"{index}-{stage}"
                dxbc = stem.with_suffix(".dxbc")
                dxbc.write_bytes(program)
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
    result = {"originalGraphs": index, **counters}
    (output / "result.json").write_text(json.dumps(result, indent=2) + "\n")
    return result, len(wanted) * 2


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
    args = parser.parse_args()
    os.umask(0o077)
    results, expected = translate(args.game_data, args.shader_inventory, args.menu_shader_audit,
                                  args.private_output, args.compiler, args.cross)
    print(json.dumps(results, sort_keys=True))
    raise SystemExit(0 if all(results.get(stage) == expected for stage in ("sampled", "spirv", "metal", "hlsl")) else 1)
