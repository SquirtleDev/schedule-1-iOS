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
compiler=("$mono/bin/mono" "$mono/lib/mono/4.5/csc.exe" -nologo -r:"$mono/lib/mono/4.5/Facades/netstandard.dll")
"${compiler[@]}" -target:library -out:"$folder/PrivateWorld.Keyboard.dll" \
    -r:"$editor/Managed/UnityEngine/UnityEngine.CoreModule.dll" "$here/DeviceKeyboard.cs"
"${compiler[@]}" -out:"$folder/LocalPlatform.exe" -r:"$folder/Unity.Cecil.dll" "$here/LocalPlatform.cs"
"$mono/bin/mono" "$folder/LocalPlatform.exe" "$folder/original.dll" "$folder/PrivateWorld.Keyboard.dll" \
    "$folder/ScheduleOne.Game.dll" "$plugins" "$editor/Managed/UnityEngine" \
    "$project/Library/ScriptAssemblies" "$root/world/preview/Library/ScriptAssemblies" "$editor/Managed" "$mono/lib/mono/4.5"
cp "$folder/PrivateWorld.Keyboard.dll" "$folder/ScheduleOne.Game.dll" "$plugins/"
