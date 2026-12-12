"""Summarize structured Unity build errors without forwarding game data."""
from collections import Counter
import json
import os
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
PLATFORM_NAMES = (
    "iOS", "iphoneos", "iphonesimulator", "iOSSimulator", "macOS", "OSX",
    "StandaloneOSX", "StandaloneOSXIntel", "StandaloneOSXIntel64", "StandaloneOSXUniversal",
    "Windows", "Windows64", "StandaloneWindows", "StandaloneWindows64", "Win64",
    "Linux", "Linux64", "StandaloneLinux64", "Android", "WebGL", "tvOS", "visionOS",
    "Metro", "WSAPlayer", "UWP", "NoTarget", "Unknown", "Editor", "Host",
    "ARM", "ARM64", "ARM64e", "x86", "x64", "x86_64", "AARCH64",
    "device", "simulator", "Metal", "Direct3D11", "Direct3D12", "Vulkan", "OpenGLCore",
)
# Fallback for multi-word or unusual tokens: keep only allowlisted names and bare integers.
UNSUPPORTED_LOOSE = re.compile(
    r"\bunsupported platform\b(?P<platform>[^\r\n]{0,80}?)\bfor\s+(?:build\s+)?target\b(?P<target>[^\r\n]{0,40})",
    re.IGNORECASE,
)
UNSUPPORTED_PLATFORM = re.compile(
    r"\bunsupported platform\s*[:=]?\s*['\"`\[]?(?P<platform>[\w.-]+)['\"`\]]?"
    r"\s+for\s+(?:build\s+)?target\s*[:=]?\s*['\"`\[]?(?P<target>[\w.-]+)",
    re.IGNORECASE,
)
PUBLIC_FRAME = re.compile(
    r"(?<![\w.])(?P<symbol>(?:UnityEditor\.(?:Build|BuildPipeline|iOS|Scripting|PlayerSettings|UnityLinker)"
    r"|UnityEngine\.GUIUtility|Unity\.Burst|Unity\.IL2CPP|il2cpp|Mono\.Linker"
    r"|Unity\.CompilationPipeline|Bee\.BuildProgram|UnityEditor\.Internal)"
    r"(?:[.+:][A-Za-z][A-Za-z0-9]*){1,12})(?=\s*\()"
)
EXCEPTION_NAMES = re.compile(r"\b(?:System\.)?(NullReferenceException|InvalidOperationException|"
                             r"PlatformNotSupportedException|NotSupportedException|ArgumentException|"
                             r"FileNotFoundException|DllNotFoundException|EntryPointNotFoundException|"
                             r"TypeLoadException|BuildFailedException|IOException)\b")
NATIVE_TARGET = re.compile(
    r"\bunsupported platform:\s*couldn[\u2019'`]?t get group name for target\s*[:=]?\s*(-?\d{1,10})(?!\d)",
    re.IGNORECASE,
)
# Unity 2022.3 BuildTarget enum. Unrecognized IDs are retained as numbers.
UNITY_TARGETS = {-2: "NoTarget", 2: "StandaloneOSX", 3: "StandaloneOSXUniversal",
                 4: "StandaloneOSXIntel", 5: "StandaloneWindows", 9: "iOS", 13: "Android",
                 17: "StandaloneLinux", 19: "StandaloneWindows64", 20: "WebGL",
                 21: "WSAPlayer", 24: "StandaloneLinux64", 25: "StandaloneLinuxUniversal",
                 27: "StandaloneOSXIntel64", 31: "PS4", 33: "XboxOne", 37: "tvOS", 38: "Switch",
                 39: "Lumin", 40: "Stadia", 41: "LinuxHeadlessSimulation", 42: "GameCoreXboxSeries",
                 43: "GameCoreXboxOne", 44: "PS5", 45: "EmbeddedLinux", 46: "QNX"}
# Obsolete or console IDs lack a group in an Editor without that module, so they are diagnosis
# candidates for "couldn't get group name" (e.g. legacy per-platform quality/importer entries).
NO_GROUP_CANDIDATES = {3, 4, 17, 25, 27, 31, 33, 38, 39, 40, 42, 43, 44, 45, 46}


def platform_name(token):
    return next((name for name in PLATFORM_NAMES if name.casefold() == token.casefold().rstrip(".")), "[detail]")


def platform_diagnostics(records, editor_log):
    """Retain only known symbols and target tokens, never paths, parameters, or log snippets."""
    findings = {}
    for message, stack, step in records:
        for match in UNSUPPORTED_PLATFORM.finditer(message):
            key = tuple(platform_name(match[name]) for name in ("platform", "target"))
            finding = findings.setdefault(key, {"platform": key[0], "target": key[1], "frames": [],
                                               "exceptions": [], "buildSteps": []})
            for field, values in (
                ("frames", PUBLIC_FRAME.findall(stack + "\n" + message)),
                ("exceptions", EXCEPTION_NAMES.findall(stack + "\n" + message)),
                ("buildSteps", [message_shape(step)] if step else []),
            ):
                for value in values:
                    if value not in finding[field] and len(finding[field]) < 12:
                        finding[field].append(value)
    # Some native subprocesses write directly to the Editor log.
    for match in UNSUPPORTED_PLATFORM.finditer(editor_log):
        key = tuple(platform_name(match[name]) for name in ("platform", "target"))
        finding = findings.setdefault(key, {"platform": key[0], "target": key[1], "frames": [],
                                           "exceptions": [], "buildSteps": []})
        finding["inEditorLog"] = True
    native = {}
    for message, stack, step in [*records, (editor_log, "", "")]:
        for match in NATIVE_TARGET.finditer(message):
            target_id = int(match[1])
            finding = native.setdefault(target_id, {
                "source": "Unity Editor GetBuildTargetGroupName",
                "diagnostic": "couldn't get group name for target",
                "targetId": target_id, "target": UNITY_TARGETS.get(target_id, "[unknown]"),
                "obsoleteOrModuleTarget": target_id in NO_GROUP_CANDIDATES,
                "frames": [], "buildSteps": [],
            })
            for field, values in (("frames", PUBLIC_FRAME.findall(stack)),
                                  ("buildSteps", [message_shape(step)] if step else [])):
                for value in values:
                    if value not in finding[field] and len(finding[field]) < 12:
                        finding[field].append(value)
    if not native and not findings:
        for message, stack, step in [*records, (editor_log, "", "")]:
            for match in UNSUPPORTED_LOOSE.finditer(message):
                def allowlisted(text):
                    names = [platform_name(t) for t in re.findall(r"[A-Za-z][\w.]*", text)]
                    return [n for n in names if n != "[detail]"][:4]
                numbers = [int(n) for n in re.findall(r"(?<![\w.])-?\d{1,6}(?![\w.])", match["target"])][:2]
                key = ("loose", tuple(allowlisted(match["platform"])), tuple(allowlisted(match["target"])),
                       tuple(numbers))
                finding = findings.setdefault(key, {
                    "source": "unparsed unsupported-platform message",
                    "platformTokens": list(key[1]), "targetTokens": list(key[2]),
                    "targetIds": numbers,
                    "targetNames": [UNITY_TARGETS.get(n, "[unknown]") for n in numbers],
                    "nonAsciiApostrophe": "\u2019" in match[0],
                    "frames": [], "buildSteps": [],
                })
                for field, values in (("frames", PUBLIC_FRAME.findall(stack)),
                                      ("buildSteps", [message_shape(step)] if step else [])):
                    for value in values:
                        if value not in finding[field] and len(finding[field]) < 12:
                            finding[field].append(value)
    return [*native.values(), *findings.values()][:12]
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


def summarize_build_diagnostics(path, editor_log=""):
    messages, kinds, files, frames = Counter(), Counter(), Counter(), Counter()
    seen = set()
    records = []
    with (path.open() if path.is_file() else open(os.devnull)) as stream:
        for raw in stream:
            try:
                record = json.loads(raw)
            except json.JSONDecodeError:
                continue
            kind = record.get("kind")
            if kind not in ("Error", "Exception", "Assert"):
                continue
            message = record.get("message") or ""
            records.append((message, record.get("stack") or "", record.get("step") or ""))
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
        "unsupportedPlatforms": platform_diagnostics(records, editor_log),
        "normalizedMessages": [
            {"message": message, "occurrences": count} for message, count in messages.most_common(24)
        ],
    }
