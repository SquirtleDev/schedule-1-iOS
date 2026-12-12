#!/usr/bin/env bash
# Build into private staging only. Do not mix the effects DLL with the original URP DLL.
set -euo pipefail
root=${PREVIEW_ROOT:?Set PREVIEW_ROOT to the licensed workspace}
world="$root/world"
project="$world/preview"
editor="$root/tools/unity/Data"
mono="$editor/MonoBleedingEdge"
here=$(cd "$(dirname "$0")" && pwd)
out=$(mktemp -d "$world/preview-plugins.XXXXXX")
urp=Unity.RenderPipelines.Universal.Runtime.dll
cp "$root/rename/Unity.Cecil.dll" "$out/"
compile_preview_tool() {
    "$mono/bin/mono" "$mono/lib/mono/4.5/csc.exe" -nologo -out:"$out/$1.exe" \
      -r:"$out/Unity.Cecil.dll" -r:"$mono/lib/mono/4.5/Facades/netstandard.dll" "$here/$1.cs"
}
refs=("$editor/Managed/UnityEngine" "$project/Assets/Plugins" "$project/Library/ScriptAssemblies" "$editor/Managed" "$mono/lib/mono/4.5")
compile_preview_tool PreviewUI
compile_preview_tool SplitEffects
compile_preview_tool BatchFrameWait
"$mono/bin/mono" "$out/PreviewUI.exe" "$world/ui-base" "$out/ui" "${refs[@]}"
"$mono/bin/mono" "$out/SplitEffects.exe" "$world/export/ExportedProject/Assets/Plugins/$urp" \
    "$project/Library/ScriptAssemblies/$urp" "$out/ui/ScheduleOne.Game.dll" "$out/plugins" "${refs[@]}"
"$mono/bin/mono" "$out/BatchFrameWait.exe" "$out/plugins/ScheduleOne.Game.dll" "$out/preview.dll" "${refs[@]}"
mv "$out/preview.dll" "$out/plugins/ScheduleOne.Game.dll"
cp "$out/ui/Unity.TextMeshPro.dll" "$out/plugins/"
cp "$world/export/ExportedProject/Assets/Plugins/$urp.meta" "$out/plugins/ScheduleOne.Effects.dll.meta"
printf 'Preview plugins in %s/plugins\n' "$out"
