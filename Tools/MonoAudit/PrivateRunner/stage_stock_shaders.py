"""Stage Unity's public stock shader sources against the recovered menu."""
import io
import json
from pathlib import Path
import posixpath
import re
import shutil
import sys
import tarfile
from concurrent.futures import ThreadPoolExecutor
from urllib.parse import quote
from urllib.request import urlopen

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "Diagnostics"))
from prepare_stock_menu_shaders import CONSOLE_GUARD, GUID, INCLUDE, SHADERS, URP_SHADERS, prepare

GRAPHICS = "https://raw.githubusercontent.com/Unity-Technologies/Graphics/03ca85dffdde4b7bc1d6870074e6f5ff9f0352a3/"
TMP_PACKAGE = "com.unity.textmeshpro-3.0.7.tgz"
TMP_RESOURCE = "package/Package Resources/TMP Essential Resources.unitypackage"


def fetch_graphics(destination):
    source_paths = [(URP_SHADERS / relative).as_posix() for relative in SHADERS.values()]
    pending = set(source_paths) | {path + ".meta" for path in source_paths}
    seen = set()

    def fetch(path):
        output = destination / path
        with urlopen(GRAPHICS + quote(path, safe="/"), timeout=30) as source:
            content = source.read(2 * 1024 * 1024 + 1)
        if len(content) > 2 * 1024 * 1024:
            raise ValueError("Unexpected size for a pinned Unity shader input.")
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_bytes(content)
        found = set()
        if not path.endswith(".meta"):
            for include in INCLUDE.finditer(content.decode("utf-8-sig")):
                name = include[2]
                relative = posixpath.normpath(
                    name if name.startswith("Packages/") else posixpath.join(posixpath.dirname(path), name)
                )
                if not relative.startswith("Packages/"):
                    raise ValueError("A pinned Unity include escaped the public package roots.")
                if relative not in CONSOLE_GUARD:
                    found.add(relative)
        return found

    with ThreadPoolExecutor(max_workers=8) as pool:
        while pending:
            seen.update(pending)
            pending = set().union(*pool.map(fetch, sorted(pending))) - seen


def export_tmp(package, destination):
    destination.mkdir(mode=0o700)
    with tarfile.open(package) as tar:
        with tar.extractfile(TMP_RESOURCE) as resource:
            archive = resource.read()
    with tarfile.open(fileobj=io.BytesIO(archive), mode="r:gz") as tar:
        for member in tar.getmembers():
            if not member.isfile() or not member.name.endswith("/pathname"):
                continue
            with tar.extractfile(member) as entry:
                path = Path(entry.read().decode().strip())
            if path.parent.as_posix() != "Assets/TextMesh Pro/Shaders" or path.suffix not in (
                ".shader", ".cginc", ".hlsl"
            ):
                continue
            asset = member.name.removesuffix("pathname") + "asset"
            for suffix in ("", ".meta"):
                with tar.extractfile(asset + suffix) as entry:
                    (destination / (path.name + suffix)).write_bytes(entry.read())


def stage_stock_shaders(project, work, unity_contents):
    graphics = work / "stock-graphics"
    tmp = work / "stock-tmp"
    overlay = work / "stock-shader-overlay"
    fetch_graphics(graphics)
    export_tmp(unity_contents / "Resources/PackageManager/Editor" / TMP_PACKAGE, tmp)
    mappings = prepare(project, graphics, overlay, tmp)
    probe_input = write_material_manifest(project, work, mappings)

    for mapping in mappings:
        for suffix in ("", ".meta"):
            relative = Path(mapping["replace"] + suffix)
            saved = work / "original-shaders" / relative
            saved.parent.mkdir(parents=True, exist_ok=True)
            (project / relative).rename(saved)
    shutil.copytree(overlay / "Assets", project / "Assets", dirs_exist_ok=True)
    migrate_shader_pointers(project, work, {item["guid"] for item in mappings})
    return probe_input


def migrate_shader_pointers(project, work, ids):
    # A ShaderImporter object keeps the Shader GUID/file ID but uses an imported
    # asset reference (3), whereas the recovered native .asset reference is 2.
    pointer = re.compile(rb"(\{fileID: 4800000, guid: ([0-9a-f]{32}), type: )2(?=\})")
    encoded_ids = {item.encode("ascii") for item in ids}
    updated_files = 0
    for folder in ("Assets", "ProjectSettings"):
        for asset in (project / folder).rglob("*"):
            if not asset.is_file():
                continue
            with asset.open("rb") as stream:
                header = stream.read(18)
                if not header.startswith((b"%YAML ", b"fileFormatVersion:")):
                    continue
                original = header + stream.read()
            updated = pointer.sub(
                lambda match: match[1] + b"3" if match[2] in encoded_ids else match[0],
                original,
            )
            if original != updated:
                backup = work / "original-shader-references" / asset.relative_to(project)
                backup.parent.mkdir(parents=True, exist_ok=True)
                backup.write_bytes(original)
                asset.write_bytes(updated)
                updated_files += 1
    print(f"PRIVATE_STOCK_SHADER_REFERENCE_FILES={updated_files}", flush=True)


def write_material_manifest(project, work, mappings, expected=94, filename="stock-menu-metal-input.json"):
    menu = (project / "Assets/Scenes/Menu.unity").read_text()
    dependencies = set(re.findall(r"\bguid: ([0-9a-f]{32})", menu))
    by_shader = {entry["guid"]: {"guid": entry["guid"], "shaderAsset": entry["with"],
                               "shaderName": entry["shader"], "materials": []}
                 for entry in mappings}
    for meta in (project / "Assets").rglob("*.mat.meta"):
        match = GUID.search(meta.read_text())
        if not match or match[1] not in dependencies:
            continue
        material = meta.with_suffix("")
        contents = material.read_text()
        binding = re.search(r"m_Shader:\s*\{fileID: (\d+), guid: ([0-9a-f]{32})", contents)
        if not binding or binding[1] != "4800000" or binding[2] not in by_shader:
            continue
        keywords = re.search(r"^  m_ValidKeywords:\s*\n((?:  - .*\n)+)", contents, re.MULTILINE)
        by_shader[binding[2]]["materials"].append({
            "path": material.relative_to(project).as_posix(),
            "keywords": re.findall(r"^  - (\S+)", keywords[1], re.MULTILINE) if keywords else [],
        })
    count = sum(len(item["materials"]) for item in by_shader.values())
    if count != expected:
        raise ValueError("Recovered shader manifest did not contain the expected material count.")
    manifest = work / filename
    manifest.write_text(json.dumps({"shaders": list(by_shader.values())}))
    return manifest


def write_particle_manifest(project, work):
    shader = project / "Assets/Shader/Shader Graphs_Particle Shader.asset"
    if not re.search(r"^--- !u!48 &4800000$", shader.read_text(), re.MULTILINE):
        raise ValueError("The Metal particle asset did not retain its original Shader file ID.")
    guid = GUID.search(shader.with_suffix(".asset.meta").read_text())
    if not guid:
        raise ValueError("The Metal particle asset has no recovered Shader GUID.")
    mapping = {"guid": guid[1], "with": shader.relative_to(project).as_posix(),
               "shader": "Shader Graphs/Particle Shader"}
    return write_material_manifest(project, work, [mapping], expected=2, filename="particle-metal-input.json")
