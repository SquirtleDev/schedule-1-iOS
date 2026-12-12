#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
root=${PREVIEW_ROOT:?}
editor="$root/tools/unity/Data"
mono="$editor/MonoBleedingEdge"
folder=$(mktemp -d "$root/world/counts.XXXXXXXX")
cp "$editor/Managed/Unity.Cecil.dll" "$folder"
"$mono/bin/mono" "$mono/lib/mono/4.5/csc.exe" -nologo -out:"$folder/MetalCounts.exe" \
    -r:"$folder/Unity.Cecil.dll" -r:"$mono/lib/mono/4.5/Facades/netstandard.dll" "$here/MetalCounts.cs"
"$mono/bin/mono" "$folder/MetalCounts.exe" "$1" "$folder/ScheduleOne.Game.dll" \
    "$(dirname "$1")" "$editor/Managed/UnityEngine" "$root/world/preview/Assets/Plugins" \
    "$root/world/preview/Library/ScriptAssemblies" "$editor/Managed" "$mono/lib/mono/4.5"
cp "$folder/ScheduleOne.Game.dll" "$2"
