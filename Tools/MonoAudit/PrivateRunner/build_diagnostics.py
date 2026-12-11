"""Summarize structured Unity build errors without forwarding game data."""
from collections import Counter
import json
import re

from resolver_diagnostics import ASSEMBLIES

WORDS = set("""
a access action added all already android api apple application argument artifact
asset assets assetbundle atlases audio available backend base binary build
building buildfailedexception built builtin bundle cannot cancellation check class
clip code command compile compiled compiler compiling compression configuration
configured contains content could create cross data database decoded declared
default define dependency dependencies dependencygraph depth directory disallowed
does duplicate editor empty engine error exception exceeded exclude executable
exists export extension failed failure file files find first font format framework
fragment generated generation getter graphics has identifier illegal image import
imported importer importing incompatible include included index input internal
invalid ios is issue library linker linking list load loaded loading location
manager material materials memory mesh metal method missing model module mono
multiple native need no not null number object objects offset only open operation
output package packages parameter path pipeline platform player plugin plugins
pointer postprocessing preprocess project property quality read reference referenced
references render renderer rendering required requirement resource resources result
return runtime scene scenes script scripts sdk selected serialize serialized
server shader shadercompiler shaders shadow signature size source stage stripping
subasset subshader support supported system target targets task texture textures
to type unable undefined unity unitylinker unknown unsupported use used validation
value variant version vertex was web windows with write xcode
argumentexception filenotfoundexception invalidoperationexception ioexception
notimplementedexception notsupportedexception nullreferenceexception platformnotsupportedexception
divisionbyzeroexception indexoutofrangeexception typeloadexception shadercompilerexception
il2cpp burst arm64 iphoneos on of in for from the this and an as by while
expected detected length greater smaller than minimum maximum actual range
tags state dependencies objects packing packed compressed non readable
may corrupted newer older previous set instance from same editor internal
""".split()) | {assembly.lower() for assembly in ASSEMBLIES}

PROBLEM = re.compile(
    r"error|fail|exception|missing|unsupported|must|invalid|unable|cannot|not found|incompatible",
    re.IGNORECASE,
)
QUOTED = re.compile(r'''"[^"\r\n]+"|'[^'\r\n]+'|`[^`\r\n]+`''')
TOKEN = re.compile(r"[\w./\\:$@-]+|\[detail\]")
UNITY_FRAME = re.compile(
    r"(?<![\w.])(?:UnityEditor\.(?:Build(?:Pipeline)?|Scripting|iOS|PlayerSettings|UnityLinker)\."
    r"|UnityEngine\.GUIUtility\.)[A-Za-z.]{1,120}\b(?=\s*\()"
)
ENGINE_FILES = {
    "ProjectSettings.asset", "EditorBuildSettings.asset", "GraphicsSettings.asset",
    "QualitySettings.asset", "ProjectVersion.txt", "globalgamemanagers", "globalgamemanagers.assets",
    "boot.config", "buildPlayerData.json", "BuildPlayerData.json", "link.xml",
    "ScriptingAssemblies.json", "RuntimeInitializeOnLoads.json", "SceneList.json",
    "PlayerAssemblies.json", "PlayerDataCache", "BuildPlayerData", "UnityEditor.iOS.Extensions.dll",
}
ROOTS = {"Assets", "Library", "Packages", "ProjectSettings", "Temp", "il2cpp", "PlayerDataCache", "Bee"}
EXTENSIONS = {".asset", ".assets", ".bundle", ".dll", ".json", ".xml", ".cs", ".shader", ".unity",
              ".yaml", ".bin", ".dat", ".txt", ".resS", ".resource", ".cache"}


def message_shape(line):
    line = QUOTED.sub(" [detail] ", line)
    shape = []
    for token in TOKEN.findall(line):
        word = token.lower().strip(".:")
        value = word if word in WORDS else "[detail]"
        if value != "[detail]" or not shape or shape[-1] != value:
            shape.append(value)
        if len(shape) == 28:
            break
    return " ".join(shape).strip()


def safe_file_identity(value):
    parts = value.replace("\\", "/").split("/")
    basename = parts[-1].strip(" ")
    root = next((part for part in parts if part in ROOTS), None)
    if basename in ENGINE_FILES:
        return "/".join(part for part in (root, basename) if part)
    extension = "." + basename.rsplit(".", 1)[-1] if "." in basename else ""
    if root or extension in EXTENSIONS:
        return "/".join(part for part in (root, "[asset]" + (extension if extension in EXTENSIONS else "")) if part)
    return None


def summarize_build_diagnostics(path):
    messages, kinds, files, frames = Counter(), Counter(), Counter(), Counter()
    seen = set()
    if not path.is_file():
        return {"counts": {}, "normalizedMessages": []}
    with path.open() as stream:
        for raw in stream:
            try:
                record = json.loads(raw)
            except json.JSONDecodeError:
                continue
            kind = record.get("kind")
            if kind not in ("Error", "Exception", "Assert"):
                continue
            message = record.get("message") or ""
            frames.update(set(UNITY_FRAME.findall(record.get("stack") or "")))
            if (kind, message) in seen:
                continue
            seen.add((kind, message))
            kinds[kind] += 1
            for line in message.splitlines()[:100]:
                if not PROBLEM.search(line):
                    continue
                if re.search(r"failed to load|was serialized", line, re.IGNORECASE):
                    paths = {safe_file_identity(quoted[1:-1]) for quoted in QUOTED.findall(line)}
                    files.update(identity for identity in paths if identity)
                shape = message_shape(line)
                if shape and shape != "[detail]":
                    messages[shape] += 1
    return {
        "counts": dict(kinds),
        "serializationFileKinds": dict(files.most_common(12)),
        "unityBuildFrames": dict(frames.most_common(12)),
        "normalizedMessages": [
            {"message": message, "occurrences": count} for message, count in messages.most_common(24)
        ],
    }
