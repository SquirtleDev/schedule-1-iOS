"""Build and stage the iOS save picker in a fresh private menu recovery."""
from pathlib import Path
import shutil
import subprocess

SOURCE = Path(__file__).resolve().parent / "SavePicker"


def stage_save_picker(project, work, editor, original_managed):
    scratch = work / "save-picker"
    scratch.mkdir(mode=0o700)
    mono = editor / "MonoBleedingEdge/bin/mono"
    compiler = editor / "DotNetSdkRoslyn/csc.dll"
    dotnet = editor / "NetCoreRuntime/dotnet"
    netstandard = editor / "NetStandard/ref/2.1.0/netstandard.dll"
    framework = editor / "UnityReferenceAssemblies/unity-4.8-api"
    unity_core = editor / "Managed/UnityEngine/UnityEngine.CoreModule.dll"
    cecil = scratch / "Unity.Cecil.dll"
    shutil.copyfile(editor / "Managed/Unity.Cecil.dll", cecil)
    bridge = scratch / "PrivateIOS.SavePicker.dll"
    patcher = scratch / "PatchSavePicker.exe"
    output = scratch / "Assembly-CSharp.dll"
    plugins = project / "Assets/Plugins"
    target = plugins / output.name
    original = scratch / "unmodified" / output.name
    original.parent.mkdir(mode=0o700)
    shutil.copyfile(target, original)

    def run(command):
        subprocess.run(command, check=True, timeout=180)

    def compile_cs(source, target_path, *refs):
        run([dotnet, compiler, "-nologo", "-warnaserror", "-noconfig", "-nostdlib+",
             "-target:library" if target_path.suffix == ".dll" else "-target:exe",
             f"-out:{target_path}",
             *(f"-r:{ref}" for ref in refs), SOURCE / source])

    compile_cs("DocumentPicker.cs", bridge, netstandard, unity_core)
    compile_cs("PatchSavePicker.cs", patcher, cecil,
               *(framework / name for name in ("mscorlib.dll", "System.dll", "System.Core.dll")))
    run([mono, patcher, original, bridge, output, original_managed, plugins])
    sdk = subprocess.check_output(["xcrun", "--sdk", "iphoneos", "--show-sdk-path"], text=True).strip()
    run(["xcrun", "--sdk", "iphoneos", "clang++", "-c", "-fobjc-arc",
         "-arch", "arm64", "-miphoneos-version-min=16.0", "-isysroot", sdk,
         "-Werror", SOURCE / "ScheduleDocumentPicker.mm", "-o", scratch / "SavePicker.o"])
    print("PRIVATE_SAVE_PICKER_NATIVE_ARM64_COMPILED", flush=True)

    ookii = plugins / "Ookii.Dialogs.dll"
    if not ookii.is_file():
        raise RuntimeError("Expected the original desktop dialog plugin.")
    for file in (ookii, ookii.with_suffix(".dll.meta")):
        shutil.move(file, original.parent / file.name)
    shutil.copyfile(output, target)
    shutil.copyfile(bridge, plugins / bridge.name)
    native = plugins / "iOS" / "ScheduleDocumentPicker.mm"
    native.parent.mkdir(exist_ok=True)
    shutil.copyfile(SOURCE / native.name, native)
