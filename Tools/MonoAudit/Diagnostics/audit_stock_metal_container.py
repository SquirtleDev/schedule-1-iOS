"""Inspect source-backed Metal shader records in the official Unity iOS module."""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import struct

from UnityPy import load
from UnityPy.enums import ShaderCompilerPlatform

from shader_parameter_blob import read_variant_parameters
from translate_graph_samples import program_entries, segments_by_platform


def source_record(record):
    version, gpu_type, _, _, _, _, keywords = struct.unpack_from("<7I", record)
    if version != 202012090 or gpu_type not in (23, 24):
        raise ValueError("Unexpected Metal shader stage version or type.")
    offset = 28
    if keywords > (len(record) - offset) // 4:
        raise ValueError("Invalid shader keyword count.")
    for _ in range(keywords):
        size, = struct.unpack_from("<I", record, offset)
        offset += 4 + ((size + 3) & ~3)
    length, = struct.unpack_from("<I", record, offset)
    offset += 4
    if length < 60 or offset + length > len(record):
        raise ValueError("Invalid Metal program payload bounds.")
    payload = record[offset:offset + length]
    magic, entrypoint, encoding, source = struct.unpack_from("<4I", payload)
    if (magic, entrypoint, encoding, source) != (0xF00DCAFE, 48, 6, 60):
        raise ValueError("Unexpected Metal program payload header.")
    if payload[entrypoint:source] != b"xlatMtlMain\x00":
        raise ValueError("Unexpected Metal program entry point.")
    aligned_end = (offset + length + 3) & ~3
    return gpu_type, payload[source:].decode("utf-8"), record[aligned_end:]


ATTRIBUTES = {"POSITION0": 0, "NORMAL0": 1, "TANGENT0": 2, "COLOR0": 3,
              **{f"TEXCOORD{index}": 4 + index for index in range(8)}}


def verify_trailer(stage, source, trailer):
    mask, count = struct.unpack_from("<II", trailer)
    if len(trailer) != 8 + 8 * count:
        raise ValueError("Unexpected binding trailer size.")
    if stage == 24:
        if mask or count:
            raise ValueError("Unexpected fragment vertex-channel data.")
        return
    channels = re.findall(r"\w+\s+(\w+)\s+\[\[\s*attribute\((\d+)\)", source)
    expected = [(ATTRIBUTES[name], 13 + int(slot)) for name, slot in channels]
    observed = list(struct.iter_unpack("<II", trailer[8:]))
    if observed != expected or mask != sum(1 << channel for channel, _ in expected):
        raise ValueError("The stored channel map disagrees with the Metal input attributes.")


def audit(resources):
    counts = Counter()
    for entry in load(str(resources)).objects:
        if entry.type.name != "Shader":
            continue
        shader = entry.read()
        for platform, segments in zip(shader.platforms, segments_by_platform(shader)):
            if platform != ShaderCompilerPlatform.kShaderCompPlatformMetal:
                continue
            counts["stockMetalShaders"] += 1
            parameters = {
                index
                for subshader in shader.m_ParsedForm.m_SubShaders
                for shader_pass in subshader.m_Passes
                for program in (shader_pass.progVertex, shader_pass.progFragment)
                for group in program.m_ParameterBlobIndices or ()
                for index in group
            }
            entries = program_entries(segments)
            if any(not 0 <= index < len(entries) for index in parameters):
                raise ValueError("Parameter index outside the stock Metal program table.")
            for index, (offset, size, segment) in enumerate(entries):
                raw = segments[segment][offset:offset + size]
                if index in parameters:
                    record = read_variant_parameters(raw)
                    counts["decodedStockMetalParameters"] += 1
                    counts["stockMetalParametersWithTextures"] += bool(record["textures"])
                    continue
                if b"metal_stdlib" not in raw:
                    counts["otherMetalRecords"] += 1
                    continue
                stage, source, trailing = source_record(raw)
                counts["stockMetalSourceStages"] += 1
                counts["stockMetalVertex" if stage == 23 else "stockMetalFragment"] += 1
                verify_trailer(stage, source, trailing)
                counts["sourceStagesWithVerifiedTrailer"] += 1
                if "#include <metal_stdlib>" not in source:
                    raise ValueError("Expected Metal source in the observed program record.")
    return counts


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("ios_default_resources", type=Path)
    args = parser.parse_args()
    counts = audit(args.ios_default_resources)
    print(json.dumps(counts, sort_keys=True))
    raise SystemExit(0 if counts["stockMetalSourceStages"] else 1)
