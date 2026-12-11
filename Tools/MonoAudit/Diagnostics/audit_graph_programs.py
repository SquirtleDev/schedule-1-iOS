"""Translate every original menu Shader Graph program in private staging."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import struct

from translate_graph_samples import dxbc_programs, original_menu_graphs, private_output, run


def has_dxil(path):
    data = path.read_bytes()
    if len(data) < 32 or not data.startswith(b"DXBC"):
        return False
    size, chunks = struct.unpack_from("<II", data, 24)
    if size != len(data) or not 0 < chunks <= (size - 32) // 4:
        return False
    offsets = struct.unpack_from(f"<{chunks}I", data, 32)
    return any(data[offset:offset + 4] == b"DXIL" for offset in offsets)


def translate_program(args, directory, item):
    digest, (stage, program) = item
    stem = directory / digest
    dxbc = stem.with_suffix(".dxbc")
    spirv = stem.with_suffix(".spv")
    hlsl = stem.with_suffix(".hlsl")
    metal = stem.with_suffix(".metal")
    dxil = stem.with_suffix(".dxil")
    dxbc.write_bytes(program)
    counts = Counter(uniqueStages=1)
    if stage not in (0, 1):
        return counts
    counts["fragment" if stage == 0 else "vertex"] += 1
    if not run([args.register_mapper, dxbc, spirv], stem.with_suffix(".spirv.log")):
        return counts
    if spirv.read_bytes()[:4] != b"\x03\x02\x23\x07":
        return counts
    counts["registerSpirv"] += 1
    if run([args.cross, spirv, "--msl", "--msl-ios", "--output", metal], stem.with_suffix(".metal.log")):
        if metal.is_file() and metal.stat().st_size:
            counts["mslSource"] += 1
    if run([args.cross, spirv, "--hlsl", "--shader-model", "50", "--output", hlsl],
           stem.with_suffix(".hlsl.log")):
        if hlsl.is_file() and hlsl.stat().st_size:
            counts["hlslSource"] += 1
            profile = "ps_6_0" if stage == 0 else "vs_6_0"
            if run([args.dxc, "-T", profile, "-E", "main", "-Fo", dxil, hlsl],
                   stem.with_suffix(".dxil.log")) and has_dxil(dxil):
                counts["dxil"] += 1
    return counts


def audit(args):
    directory = private_output(args.private_output)
    originals = {}
    counts = Counter()
    for shader in original_menu_graphs(args.game_data, args.shader_inventory, args.menu_shader_audit):
        counts["originalGraphs"] += 1
        for stage, program in dxbc_programs(shader):
            counts["originalStageOccurrences"] += 1
            originals.setdefault(hashlib.sha256(program).hexdigest(), (stage, program))
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        for result in pool.map(lambda item: translate_program(args, directory, item), originals.items()):
            counts.update(result)
    (directory / "result.json").write_text(json.dumps(counts, sort_keys=True, indent=2) + "\n")
    return counts


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_data", type=Path)
    parser.add_argument("shader_inventory", type=Path)
    parser.add_argument("menu_shader_audit", type=Path)
    parser.add_argument("private_output", type=Path)
    parser.add_argument("--register-mapper", type=Path, required=True)
    parser.add_argument("--cross", default="spirv-cross")
    parser.add_argument("--dxc", default="dxc")
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    os.umask(0o077)
    result = audit(args)
    print(json.dumps(result, sort_keys=True))
    expected = result["uniqueStages"]
    raise SystemExit(0 if expected and all(result[key] == expected for key in
                                          ("registerSpirv", "mslSource", "hlslSource", "dxil")) else 1)
