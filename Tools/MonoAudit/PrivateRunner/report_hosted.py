"""Print allowlisted facts, never raw private game logs."""
import json
import os
from pathlib import Path
import re

from run_private import import_status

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
    "spacePreflightFailed": "Keep at least 15 GiB free" in launch,
    "verifiedUnsignedIPhoneOSBinary": "Verified unsigned ARM64 iPhoneOS executable in private staging." in launch,
}
if raw_menu_log:
    known = ("System.Windows.Forms", "UnityEngine.UI", "Unity.InputSystem", "Unity.TextMeshPro",
             "Unity.RenderPipelines.Universal", "Unity.Burst", "Steamworks", "Assembly-CSharp",
             "UnityEditor", "netstandard", "UnityEngine.CoreModule")
    errors = [line for line in raw_menu_log.splitlines() if re.search(r"\berror CS\d+\b", line)]
    result["compilerErrorCount"] = len(errors)
    result["knownNamesInCompilerErrors"] = [name for name in known if any(name in line for line in errors)]
print(json.dumps(result, sort_keys=True))
