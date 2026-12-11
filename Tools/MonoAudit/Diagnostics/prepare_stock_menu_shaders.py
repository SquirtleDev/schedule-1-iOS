"""Prepare a private stock-URP shader overlay without editing game assets."""
import argparse
import json
from pathlib import Path
import re
import os

SHADERS = {
    "Universal Render Pipeline/Lit": "Lit.shader",
    "Universal Render Pipeline/Unlit": "Unlit.shader",
    "Universal Render Pipeline/Particles/Unlit": "Particles/ParticlesUnlit.shader",
    "Universal Render Pipeline/Particles/Simple Lit": "Particles/ParticlesSimpleLit.shader",
}
SHADER_ID = 4800000
TYPE = {
    "color": 0, "vector": 1, "float": 2, "range": 3, "2d": 4,
    "3d": 4, "cube": 4, "2darray": 4, "cubearray": 4, "int": 5, "integer": 5,
}
GUID = re.compile(r"^guid: ([0-9a-f]{32})$", re.MULTILINE)
PROPERTIES = re.compile(
    r'^\s*(?:\[[^\]\n]+\]\s*)*([A-Za-z_]\w*)\s*\(\s*"[^"]+"\s*,\s*(\w+)',
    re.MULTILINE,
)


def prepare(project, package_shader_dir, destination):
    project = project.resolve()
    destination = destination.resolve()
    if project == destination or project in destination.parents:
        raise ValueError("Keep the shader overlay outside the recovered project.")
    if any((parent / ".git").exists() for parent in (destination, *destination.parents)):
        raise ValueError("Keep recovered shader GUIDs outside the Git checkout.")
    source_folder = project / "Assets/Shader"
    paths = []
    files = {}
    for name, relative in SHADERS.items():
        original = source_folder / (name.replace("/", "_") + ".asset")
        original_text = original.read_text()
        if not re.search(rf"^--- !u!48 &{SHADER_ID}$", original_text, re.MULTILINE):
            raise ValueError(f"Unexpected recovered shader file ID for {name}.")
        meta = original.with_suffix(".asset.meta").read_text()
        guid = GUID.search(meta)
        if not guid:
            raise ValueError(f"Recovered shader GUID missing for {name}.")
        stock = package_shader_dir / relative
        source = stock.read_text(encoding="utf-8-sig")
        match = re.search(r'^Shader "([^"]+)"', source, re.MULTILINE)
        if not match or match[1] != name:
            raise ValueError(f"Shader declaration differs for {name}.")
        serialized_properties = original_text.split("    m_SubShaders:", 1)[0]
        serialized = re.findall(
            r"^\s*- m_Name: (\S+)\s*\n\s+m_Description:[^\n]*\n"
            r"\s+m_Attributes:[\s\S]*?\n\s+m_Type: (\d+)\s*$",
            serialized_properties,
            re.MULTILINE,
        )
        expected_count = len(re.findall(r"^\s*- m_Name: ", serialized_properties, re.MULTILINE))
        recovered = {key: int(kind) for key, kind in serialized}
        candidate = {key: TYPE[kind.lower()] for key, kind in PROPERTIES.findall(source.split("SubShader", 1)[0])}
        if len(recovered) != expected_count or not recovered or recovered != candidate:
            raise ValueError(f"Shader property contract differs for {name}.")
        stock_meta = stock.with_suffix(".shader.meta").read_text()
        updated_meta, replaced = GUID.subn("guid: " + guid[1], stock_meta)
        if replaced != 1 or "ShaderImporter:" not in stock_meta:
            raise ValueError(f"Unity ShaderImporter metadata missing for {name}.")
        previous = original.relative_to(project)
        replacement = previous.with_suffix(".shader")
        paths.append({
            "shader": name, "properties": len(recovered), "guid": guid[1],
            "localFileId": SHADER_ID, "replace": str(previous), "with": str(replacement),
        })
        files[replacement] = source
        files[replacement.with_suffix(".shader.meta")] = updated_meta

    destination.mkdir(mode=0o700)
    for relative, contents in files.items():
        path = destination / relative
        path.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
        path.write_text(contents)
    (destination / "overlay.json").write_text(json.dumps(paths, indent=2) + "\n")
    return paths


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("recovered_project", type=Path)
    parser.add_argument("stock_urp_shaders", type=Path)
    parser.add_argument("private_output", type=Path)
    args = parser.parse_args()
    os.umask(0o077)
    rows = prepare(args.recovered_project, args.stock_urp_shaders, args.private_output)
    print(json.dumps([{"shader": row["shader"], "properties": row["properties"]} for row in rows]))
