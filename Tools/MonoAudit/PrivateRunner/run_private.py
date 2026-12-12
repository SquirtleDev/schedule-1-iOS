"""Run the original menu import entirely on a licensed private macOS machine."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import plistlib
import re
import shutil
import socket
import subprocess
import sys
import time
from urllib.parse import urlencode
from urllib.request import ProxyHandler, Request, build_opener

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from download_drive import OAUTH_FIELDS, download
from stage_zip import stage
from stage_stock_shaders import stage_stock_shaders, write_particle_manifest
from stage_save_picker import stage_save_picker

FILE_ID = "1YqtJTMzScDC-lDoIZw-ZBUapVjQaTHOR"
ARCHIVE_SHA = "fc95b4916156f89fc873637d361acac1650253921273f6a8a8211715a6e4d768"
MENU_INPUTS = (
    "level0", "globalgamemanagers", "globalgamemanagers.assets",
    "sharedassets0.assets", "sharedassets0.assets.resS", "sharedassets0.resource",
)
MENU_ROOT = "Schedule I/Schedule I_Data/"


def menu_zip_member(name):
    if not name.startswith(MENU_ROOT):
        return False
    relative = name.removeprefix(MENU_ROOT)
    return relative in MENU_INPUTS or (
        relative.startswith("Managed/") and relative.count("/") == 1 and relative.endswith(".dll")
    )


def editor_env():
    return {name: value for name, value in os.environ.items()
            if name not in OAUTH_FIELDS.values() and name != "GOOGLE_DRIVE_TOKEN"}


def unity(executable, project, method, log, *args):
    command = [executable, "-batchmode", "-nographics", "-quit", "-buildTarget", "iOS",
               "-projectPath", project, "-executeMethod", method, "-logFile", log, *args]
    with log.with_suffix(".launcher.log").open("wb") as launcher:
        return subprocess.run(command, env=editor_env(), stdout=launcher,
                              stderr=subprocess.STDOUT, timeout=2700).returncode


def recover_menu(ripper, data, work, particle_override=None):
    subset = work / "menu-input" / "Schedule I_Data"
    (subset / "Managed").mkdir(parents=True)
    for name in MENU_INPUTS:
        source = particle_override if particle_override and name == particle_override.name else data / name
        if source.is_file():
            os.link(source, subset / name)
    for source in (data / "Managed").glob("*.dll"):
        os.link(source, subset / "Managed" / source.name)

    destination = work / "menu-export"
    destination.mkdir()
    client = build_opener(ProxyHandler({}))
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    base = f"http://127.0.0.1:{port}"

    def post(route, values):
        request = Request(base + route, data=urlencode(values).encode("ascii"))
        with client.open(request, timeout=900) as response:
            response.read()

    with (work / "assetripper.log").open("wb") as log:
        process = subprocess.Popen([ripper, "--headless", "--port", str(port)], cwd=work,
                                   env=editor_env(), stdout=log, stderr=subprocess.STDOUT)
        try:
            for _ in range(100):
                if process.poll() is not None:
                    raise RuntimeError("AssetRipper exited before starting. See the private log.")
                try:
                    with client.open(base, timeout=1) as response:
                        response.read(1024)
                    break
                except OSError:
                    time.sleep(0.15)
            else:
                raise RuntimeError("AssetRipper did not open its localhost service.")
            post("/Settings/Update", {
                "ScriptExportMode": "DllExportWithoutRenaming", "ShaderExportMode": "Yaml",
            })
            post("/LoadFolder", {"Path": str(subset)})
            post("/Export/UnityProject", {"Path": str(destination)})
        finally:
            process.terminate()
            try:
                process.wait(timeout=10)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()

    project = destination / "ExportedProject"
    if not (project / "Assets/Scenes/Menu.unity").is_file():
        raise RuntimeError("No original Menu.unity was exported. See the private AssetRipper log.")

    plugins = project / "Assets/Plugins"
    for name in ("Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll"):
        importer = plugins / (name + ".meta")
        if not importer.is_file() or not (plugins / name).is_file():
            raise RuntimeError("AssetRipper did not export the expected gameplay DLL importer.")
        shutil.copyfile(data / "Managed" / name, plugins / name)
    return project


def import_status(log):
    if not log.is_file():
        return {}
    contents = log.read_text(errors="replace")
    matches = re.findall(r"PRIVATE_MENU_IMPORT roots=(\d+) missingScripts=(\d+)", contents)
    return {
        "licensingError": "No valid Unity Editor license found" in contents,
        "compilerErrorCodes": sorted(set(re.findall(r"\berror (CS\d+)\b", contents))),
        "packageResolutionError": "An error occurred while resolving packages" in contents,
        "sceneResult": dict(zip(("roots", "missingScripts"), map(int, matches[-1]))) if matches else None,
        "xcodeExported": "PRIVATE_MENU_XCODE_EXPORT_COMPLETE" in contents,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", required=True, type=Path)
    parser.add_argument("--assetripper", type=Path)
    parser.add_argument("--work", required=True, type=Path)
    source = parser.add_mutually_exclusive_group()
    source.add_argument("--archive", type=Path, help="Use an existing verified original ZIP.")
    source.add_argument("--project", type=Path, help="Reuse a previously reconstructed private project.")
    parser.add_argument("--check-stock-metal", action="store_true",
                        help="Test matching stock shader candidates in a freshly recovered private menu.")
    parser.add_argument("--link-ios", action="store_true", help="Attempt an unsigned Xcode build after import.")
    parser.add_argument("--stage-ios-save-picker", action="store_true",
                        help="Apply the tested save-picker adaptation to a fresh private recovery.")
    parser.add_argument("--stage-particle-metal", action="store_true",
                        help="Import the recovered original particle shader with native Metal stages.")
    args = parser.parse_args()
    if (args.check_stock_metal or args.stage_ios_save_picker or args.stage_particle_metal) and args.project:
        parser.error("Private overlays require a fresh recovery.")
    linux_export_only = sys.platform.startswith("linux") and os.getenv("PRIVATE_LINUX_EXPORT_ONLY") == "1"
    if sys.platform != "darwin" and not linux_export_only:
        parser.error("Run on the authorized macOS host.")
    os.umask(0o077)
    work = args.work.resolve()
    private_paths = (work, args.project.resolve()) if args.project else (work,)
    if any((parent / ".git").exists() for item in private_paths for parent in (item, *item.parents)):
        parser.error("The work directory and recovered project must be outside the Git worktree.")
    if not os.access(args.unity, os.X_OK):
        parser.error("The Unity path must be executable.")
    if not args.project and (not args.assetripper or not os.access(args.assetripper, os.X_OK)):
        parser.error("Provide an executable AssetRipper path to reconstruct the menu.")
    if not args.project and shutil.disk_usage(work.parent).free < 10 * 1024 ** 3:
        parser.error("Keep at least 10 GiB free for archive download, menu extraction and reconstruction.")
    work.mkdir(mode=0o700)

    probe = work / "license-probe"
    shutil.copytree(HERE / "Probe", probe)
    license_log = work / "unity-license.log"
    if unity(args.unity.resolve(), probe, "PrivateRunnerProbe.Verify", license_log) != 0 or not (
        license_log.is_file() and "PRIVATE_RUNNER_UNITY_EDITOR_READY" in license_log.read_text(errors="replace")
    ):
        print("Unity license or iOS module preflight failed. See the private unity-license.log.")
        return 1
    print("Licensed Unity Editor and iOS module verified on this host.", flush=True)

    if args.project:
        project = args.project.resolve()
        if not (project / "Assets/Scenes/Menu.unity").is_file():
            raise RuntimeError("The existing project does not contain the recovered menu.")
    else:
        archive = args.archive or work / "mono.zip"
        if args.archive:
            with archive.open("rb") as stream:
                actual_sha = hashlib.file_digest(stream, "sha256").hexdigest()
        else:
            actual_sha = download(FILE_ID, archive)["sha256"]
        if actual_sha != ARCHIVE_SHA:
            raise RuntimeError("Input does not match the verified Mono archive.")
        stage(archive, work / "game", include=menu_zip_member)
        data = work / "game" / "Schedule I" / "Schedule I_Data"
        particle = None
        if args.stage_particle_metal:
            contents = args.unity.resolve().parents[1]
            baseline = contents / "PlaybackEngines/iOSSupport/Trampoline/Data/unity default resources"
            if not baseline.is_file():
                baseline = contents / "Resources/unity default resources"
            staging = work / "particle-metal"
            if not baseline.is_file():
                print("PRIVATE_PARTICLE_FALLBACK baseline-missing", flush=True)
            else:
                try:
                    result = subprocess.run(
                        ["/bin/bash", HERE.parent / "Diagnostics/run_graph_metal_pass.sh",
                         "--serialize", data, baseline, staging], env=editor_env(), timeout=400
                    )
                    candidate = staging / "replacement/sharedassets0.assets"
                    if result.returncode == 0 and candidate.is_file():
                        particle = candidate
                    else:
                        print("PRIVATE_PARTICLE_FALLBACK staging-failed", flush=True)
                except subprocess.TimeoutExpired:
                    print("PRIVATE_PARTICLE_FALLBACK staging-timeout", flush=True)
        project = recover_menu(args.assetripper.resolve(), data, work, particle)
        if args.stage_ios_save_picker:
            stage_save_picker(project, work, args.unity.resolve().parents[1], data / "Managed")
    editor_scripts = project / "Assets/Editor/MonoAudit"
    editor_scripts.mkdir(parents=True, exist_ok=True)
    for name in ("ImportOriginalMenu.cs", "StockMenuMetalProbe.cs"):
        source_script = HERE / name
        destination = editor_scripts / name
        if destination.exists() and destination.read_bytes() != source_script.read_bytes():
            raise RuntimeError("An existing private menu probe script differs from this revision.")
        shutil.copyfile(source_script, destination)
    stock_input = stage_stock_shaders(project, work, args.unity.resolve().parents[1]) if args.check_stock_metal else None
    log = work / "unity-menu.log"
    xcode = work / "Xcode"
    extra = ("-privateMenuExport", xcode) if args.link_ios else ()
    if stock_input:
        extra += ("-privateStockMetalCheck", stock_input)
    if args.stage_particle_metal and particle is not None:
        extra += ("-privateParticleMetalCheck", write_particle_manifest(project, work))
    code = unity(args.unity.resolve(), project, "ImportOriginalMenu.Run", log, *extra)
    summary = import_status(log)
    print(json.dumps(summary, sort_keys=True))
    if code or not summary.get("sceneResult") or summary["sceneResult"]["missingScripts"]:
        return 1
    if args.link_ios:
        if not summary["xcodeExported"]:
            return 1
        if linux_export_only:
            print("Xcode project exported; linking requires macOS and was skipped.")
            return 0
        with (work / "xcodebuild.log").open("wb") as build_log:
            result = subprocess.run(
                ["xcodebuild", "-project", xcode / "Unity-iPhone.xcodeproj", "-scheme", "Unity-iPhone",
                 "-configuration", "Release", "-destination", "generic/platform=iOS",
                 "-derivedDataPath", work / "DerivedData", "CODE_SIGNING_ALLOWED=NO",
                 "ARCHS=arm64", "ONLY_ACTIVE_ARCH=NO", "build"],
                env=editor_env(), stdout=build_log, stderr=subprocess.STDOUT, timeout=2700)
        print("Private unsigned ARM64 build exit code:", result.returncode)
        if result.returncode:
            return 1
        products = work / "DerivedData/Build/Products/Release-iphoneos"
        apps = list(products.glob("*.app"))
        if len(apps) != 1:
            raise RuntimeError("Expected one private iPhoneOS application bundle.")
        with (apps[0] / "Info.plist").open("rb") as info:
            executable = apps[0] / plistlib.load(info)["CFBundleExecutable"]
        subprocess.run(["xcrun", "lipo", executable, "-verify_arch", "arm64"],
                       env=editor_env(), check=True, capture_output=True)
        platform = subprocess.check_output(["xcrun", "vtool", "-show-build", executable],
                                           env=editor_env(), text=True)
        if not re.search(r"^\s*platform\s+IOS\s*$", platform, flags=re.MULTILINE):
            raise RuntimeError("The linked ARM64 executable did not report iPhoneOS.")
        print("Verified unsigned ARM64 iPhoneOS executable in private staging.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
