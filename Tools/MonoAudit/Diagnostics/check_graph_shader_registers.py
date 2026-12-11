"""Check decoded Unity bindings against SPIR-V with original D3D register indices."""
import argparse
from collections import Counter
import json
from pathlib import Path
import subprocess


def slots(records, key="slot"):
    return {index for record in records if (index := record.get(key)) is not None and index >= 0}


def binding_slots(record):
    common = record["unityBindings"]
    variant = record["variantParameters"]
    return {
        "ubos": slots(common["m_ConstantBufferBindings"]) | slots(variant["bufferBindings"]),
        "separate_images": slots(common["m_TextureParams"]) | slots(variant["textures"]),
        "separate_samplers": (
            slots(common["m_TextureParams"], "samplerSlot")
            | slots(common["m_Samplers"])
            | slots(variant["textures"], "samplerSlot")
            | slots(variant["inlineSamplers"])
        ),
    }


def check(bindings, spirv, cross):
    families = {"ubos": 2, "separate_images": 0, "separate_samplers": 3}
    results = Counter()
    for filename in sorted(bindings.glob("*.bindings.json")):
        name = filename.name.removesuffix(".bindings.json")
        variants = [record for record in json.loads(filename.read_text())
                    if "variantParameters" in record]
        results["samples"] += 1
        results["decodedSamples"] += bool(variants)
        if not variants:
            continue
        reflection = json.loads(subprocess.check_output(
            [cross, spirv / f"{name}.spv", "--reflect"], timeout=30
        ))
        actual = {}
        for family, descriptor_set in families.items():
            resources = reflection.get(family, [])
            if any(resource["set"] != descriptor_set for resource in resources):
                raise ValueError("Expected register-preserving SPIR-V descriptor sets.")
            actual[family] = {resource["binding"] for resource in resources}
        if any(reflection.get(key) for key in ("images", "ssbos", "textures", "storage_images")):
            raise ValueError("Unexpected resource types in sampled shader.")

        for variant in variants:
            results["decodedVariants"] += 1
            mapped = binding_slots(variant)
            for family, registers in actual.items():
                results[family + "CheckedVariants"] += 1
                results[family + "CoveredVariants"] += registers <= mapped[family]
            results["allRegistersCoveredVariants"] += all(
                registers <= mapped[family] for family, registers in actual.items()
            )
    return results


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bindings", type=Path)
    parser.add_argument("register_preserving_spirv", type=Path)
    parser.add_argument("--cross", default="spirv-cross")
    args = parser.parse_args()
    results = check(args.bindings, args.register_preserving_spirv, args.cross)
    print(json.dumps(results, sort_keys=True))
    complete = (results["samples"] > 0 and results["samples"] == results["decodedSamples"]
                and results["allRegistersCoveredVariants"] == results["decodedVariants"])
    raise SystemExit(0 if complete else 1)
