#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
root=${PREVIEW_ROOT:?}
project=$(realpath "${1:?Closed private project}")
plugins="$project/Assets/Plugins"
test ! -e "$project/Temp/UnityLockfile"
test -f "$plugins/ScheduleOne.Game.dll"
test -f "$plugins/ScheduleOne.Effects.dll"
editor="$root/tools/unity/Data"
mono="$editor/MonoBleedingEdge"
folder=$(mktemp -d "$root/world/local.XXXXXXXX")
echo "Original retained in $folder"
cp "$plugins/ScheduleOne.Game.dll" "$folder/original.dll"
cp "$editor/Managed/Unity.Cecil.dll" "$folder"
"$mono/bin/mono" "$mono/lib/mono/4.5/csc.exe" -nologo -r:"$mono/lib/mono/4.5/Facades/netstandard.dll" \
    -out:"$folder/FixProperties.exe" -r:"$folder/Unity.Cecil.dll" "$here/FixProperties.cs" "$here/OfflineEvents.cs"
"$mono/bin/mono" "$folder/FixProperties.exe" "$folder/original.dll" "$folder/ScheduleOne.Game.dll" \
    "$plugins" "$editor/Managed/UnityEngine" "$project/Library/ScriptAssemblies" "$editor/Managed" "$mono/lib/mono/4.5"
cp "$folder/ScheduleOne.Game.dll" "$plugins/"
