"""Print allowlisted facts, never raw private game logs."""
import json
import os
from pathlib import Path
import re

from run_private import import_status
from build_diagnostics import summarize_build_diagnostics
from resolver_diagnostics import summarize_resolution, summarize_resolution_context

entry = os.getenv("PRIVATE_JOB_DIR")
if not entry:
    print("Private staging was not created.")
    raise SystemExit(0)

root = Path(entry)
work = root / "work"
log = work / "unity-menu.log"
pipeline = root / "private-pipeline.log"
launch = pipeline.read_text(errors="replace") if pipeline.is_file() else ""
raw_menu_log = log.read_text(errors="replace") if log.is_file() else ""
result = {
    "archiveVerified": (root / "archive-verified").is_file(),
    "runnerReconstructionComplete": (work / "menu-export/ExportedProject/Assets/Scenes/Menu.unity").is_file(),
    "editorImportAttempted": log.is_file(),
    "unity": import_status(log),
    "privateRunnerPreflightFailed": "Unity license or iOS module preflight failed." in launch,
    "spacePreflightFailed": bool(re.search(r"Keep at least \d+ GiB free", launch)),
    "verifiedUnsignedIPhoneOSBinary": "Verified unsigned ARM64 iPhoneOS executable in private staging." in launch,
    "savePickerPatched": "PRIVATE_SAVE_PICKER_PATCHED import=1 export=1 desktopReferences=0" in launch,
    "savePickerNativeARM64Compiled": "PRIVATE_SAVE_PICKER_NATIVE_ARM64_COMPILED" in launch,
    "particleShaderStaged": "PRIVATE_PARTICLE_SHADER_STAGED" in launch,
    "buildDiagnostics": summarize_build_diagnostics(work / "build-errors.jsonl", raw_menu_log),
}
fallback = re.search(r"PRIVATE_PARTICLE_FALLBACK (baseline-missing|staging-failed|staging-timeout)", launch)
if fallback:
    result["particleFallback"] = fallback[1]
    for message in ("HLSLcc compiler build failed.", "Unity asset inspector installation failed.",
                    "Private shader input staging failed.", "Original shader program reflection failed."):
        if message in launch:
            result["particleStageFailure"] = message
            break
if not result["savePickerPatched"]:
    result["savePickerCompilerCodes"] = sorted(set(re.findall(r"\berror (CS\d+)\b", launch)))
if result["savePickerPatched"] and not result["savePickerNativeARM64Compiled"]:
    result["savePickerNativeDiagnostics"] = {
        "sdkMissing": bool(re.search(r"unable to find utility|SDK .* cannot be located", launch, re.I)),
        "compileErrors": len(re.findall(r"\berror:", launch)),
    }
if raw_menu_log:
    known = ("System.Windows.Forms", "UnityEngine.UI", "Unity.InputSystem", "Unity.TextMeshPro",
             "Unity.RenderPipelines.Universal", "Unity.Burst", "Steamworks", "Assembly-CSharp",
             "UnityEditor", "netstandard", "UnityEngine.CoreModule")
    errors = [line for line in raw_menu_log.splitlines() if re.search(r"\berror CS\d+\b", line)]
    result["compilerErrorCount"] = len(errors)
    result["knownNamesInCompilerErrors"] = [name for name in known if any(name in line for line in errors)]
    result["xcodeExportStarted"] = "PRIVATE_MENU_XCODE_EXPORT_STARTED" in raw_menu_log
    build = re.findall(
        r"PRIVATE_MENU_BUILD_REPORT result=(Succeeded|Failed|Cancelled|Unknown) errors=(\d+) warnings=(\d+)",
        raw_menu_log,
    )
    if build:
        status, errors, warnings = build[-1]
        result["buildReport"] = {"result": status, "errors": int(errors), "warnings": int(warnings)}
    patterns = {
        "assemblyResolution": r"Failed to resolve assembly|AssemblyResolutionException|Unable to resolve reference|Could not load file or assembly",
        "duplicateAssemblies": r"Multiple precompiled assemblies|duplicate assembly|Assembly with name .+ already exists",
        "nativePluginImport": r"plugin .+ not compatible|libraries are not found|not a valid Mach-O|Windows native binary",
        "shaderCompile": r"Shader error in|shader compilation failed|no supported shader|failed to compile shader",
        "il2cpp": r"IL2CPP (?:error|failed)|il2cpp(?:\.exe)? did not run properly|Exception in IL2CPP",
        "managedLinker": r"UnityLinker (?:failed|error)|ILLink(?:er)? failed|error IL\d+",
        "burst": r"Burst (?:Compiler )?(?:error|failed)|error BC\d+",
        "appleSdk": r"(?:Could not find|Unable to locate|No) (?:valid )?Xcode|iOS SDK .* not found",
        "appIdentifier": r"(?:invalid|illegal|unsupported) (?:iOS )?(?:application|bundle) identifier",
        "appVersion": r"(?:invalid|illegal) (?:iOS )?(?:bundle|build|application) version",
        "unsupportedType": r"PlatformNotSupportedException|NotSupportedException",
    }
    result["buildCategories"] = [key for key, pattern in patterns.items()
                                 if re.search(pattern, raw_menu_log, flags=re.IGNORECASE)]
    result["errorCodeFamilies"] = sorted(set(re.findall(r"\berror ((?:BC|CS|IL)\d+)\b", raw_menu_log)))
    error_lines = [
        line for line in raw_menu_log.splitlines()
        if re.search(r"error|failed|exception", line, flags=re.IGNORECASE)
    ]
    result["knownNamesInBuildErrors"] = [name for name in known if any(name in line for line in error_lines)]
    result["errorLineCount"] = len(error_lines)
    result["assemblyResolutionEdges"] = summarize_resolution(raw_menu_log)
    result["assemblyResolutionContext"] = summarize_resolution_context(raw_menu_log)
    result["usedIPhoneNetStandardProfile"] = "PRIVATE_MENU_IOS_NET_STANDARD" in raw_menu_log
    metal = re.findall(r"PRIVATE_MENU_STOCK_METAL shaders=(\d+) materials=(\d+) bound=(\d+) stages=(\d+) failures=(\d+)",
                       raw_menu_log)
    if metal:
        result["stockMetalProbe"] = dict(zip(("shaders", "materials", "bound", "stages", "failures"), map(int, metal[-1])))
    identities = re.findall(r"PRIVATE_MENU_STOCK_ASSET_IDENTITIES shaders=(\d+) materials=(\d+)", raw_menu_log)
    if identities:
        result["stockAssetIdentities"] = dict(zip(("shaders", "materials"), map(int, identities[-1])))
    particle = re.findall(r"PRIVATE_MENU_PARTICLE_METAL identity=(0|1) passes=(\d+) bound=(\d+)", raw_menu_log)
    if particle:
        result["particleMetal"] = dict(zip(("identity", "passes", "bound"), map(int, particle[-1])))
    particle_passes = re.findall(
        r"PRIVATE_MENU_PARTICLE_PASS (Universal Forward|DepthNormalsOnly|ShadowCaster|GBuffer) present=(0|1)",
        raw_menu_log,
    )
    if particle_passes:
        result["particlePasses"] = {name: present == "1" for name, present in particle_passes}
    light_modes = re.findall(r"PRIVATE_MENU_PARTICLE_LIGHTMODE index=(\d{1,2}) mode=(\[none\]|\[other\]|[A-Za-z0-9]{1,32})", raw_menu_log)
    if light_modes:
        result["particleLightModes"] = {index: mode for index, mode in light_modes}
print(json.dumps(result, sort_keys=True))
