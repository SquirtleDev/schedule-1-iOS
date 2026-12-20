#!/usr/bin/env bash
# Prepare a separate iOS plugin overlay. Do not mix it into the Linux play-test project.
set -euo pipefail
umask 077
root=${PREVIEW_ROOT:?}
world="$root/world"
project="$world/preview"
editor="$root/tools/unity/Data"
mono="$editor/MonoBleedingEdge"
here=$(cd "$(dirname "$0")" && pwd)
source_dir="$here/../PrivateRunner/SavePicker"
original="$world/game/Schedule I/Schedule I_Data/Managed"
out=$(mktemp -d "$world/ios-overlay.XXXXXXXX")
echo "$out"
mkdir -p "$out/base" "$out/Plugins/iOS"
cp "$editor/Managed/Unity.Cecil.dll" "$out/"
roslyn=("$editor/NetCoreRuntime/dotnet" "$editor/DotNetSdkRoslyn/csc.dll" -nologo -warnaserror -noconfig -nostdlib+)
framework="$editor/UnityReferenceAssemblies/unity-4.8-api"
"${roslyn[@]}" -target:library -out:"$out/Plugins/PrivateIOS.SavePicker.dll" \
    -r:"$editor/NetStandard/ref/2.1.0/netstandard.dll" -r:"$editor/Managed/UnityEngine/UnityEngine.CoreModule.dll" "$source_dir/DocumentPicker.cs"
"${roslyn[@]}" -target:exe -out:"$out/PatchSavePicker.exe" -r:"$out/Unity.Cecil.dll" \
    -r:"$framework/mscorlib.dll" -r:"$framework/System.dll" -r:"$framework/System.Core.dll" "$source_dir/PatchSavePicker.cs"
"$mono/bin/mono" "$out/PatchSavePicker.exe" "$original/Assembly-CSharp.dll" "$out/Plugins/PrivateIOS.SavePicker.dll" \
    "$out/base/Assembly-CSharp.dll" "$original" "$project/Assets/Plugins"
cp "$project/Assets/Plugins/ScheduleOne.Game.dll.meta" "$out/base/Assembly-CSharp.dll.meta"
for tool in Rename SplitEffects; do
    "$mono/bin/mono" "$mono/lib/mono/4.5/csc.exe" -nologo -out:"$out/$tool.exe" \
        -r:"$out/Unity.Cecil.dll" -r:"$mono/lib/mono/4.5/Facades/netstandard.dll" "$here/$tool.cs"
done
refs=("$out/Plugins" "$editor/Managed/UnityEngine" "$project/Assets/Plugins" "$project/Library/ScriptAssemblies" "$editor/Managed" "$mono/lib/mono/4.5")
"$mono/bin/mono" "$out/Rename.exe" "$out/base" "${refs[@]}" "$original"
urp=Unity.RenderPipelines.Universal.Runtime.dll
"$mono/bin/mono" "$out/SplitEffects.exe" "$world/export/ExportedProject/Assets/Plugins/$urp" \
    "$project/Library/ScriptAssemblies/$urp" "$out/base/ScheduleOne.Game.dll" "$out/Plugins" "${refs[@]}"
cp "$project/Assets/Plugins/"ScheduleOne.{Game,Effects}.dll.meta "$out/Plugins/"
cp "$source_dir/ScheduleDocumentPicker.mm" "$out/Plugins/iOS/"
mkdir -p "$out/Editor"
cp "$here/WorldIOSBuild.cs" "$here/TutorialMediaBuild.cs" "$here/FogBuildCleanup.cs" "$here/WorldScenePreparation.cs" "$out/Editor/"
cp "$here/DeviceLifetime.cs" "$out/"
cp "$here/StreamingTutorial.cs" "$out/"
bash "$here/prepare-tutorial-media.sh" "$project/Assets/VideoClip" "$out/StreamingAssets/TutorialMedia"
mkdir -p "$out/Scenes"
python=${UNITYPY_PYTHON:-"$root/run1/particle-metal/python/bin/python"}
"$python" "$here/clean-tutorial.py" "$world/game/Schedule I/Schedule I_Data/level2" \
    "$project/Assets/Scenes/Tutorial.unity" "$out/Scenes/Tutorial.unity"
printf 'iOS overlay staged at %s\n' "$out"
