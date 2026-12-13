#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
u=${PREVIEW_ROOT:?}/tools/unity/Data
p=$(realpath "${1:?Closed staged Unity project}")
test ! -f "$p/Temp/UnityLockfile"
plugins=$p/Assets/Plugins
out=$(mktemp -d "$(dirname "$p")/device-pointer.XXXXXXXX")
echo "Backup $out"
cp "$plugins/ScheduleOne.Game.dll" "$out/"
cp "$u/Managed/Unity.Cecil.dll" "$out/"
mono="$u/MonoBleedingEdge/bin/mono"
"$mono" "$u/MonoBleedingEdge/lib/mono/4.5/csc.exe" -nologo -out:"$out/Patch.exe" -r:"$out/Unity.Cecil.dll" -r:"$u/MonoBleedingEdge/lib/mono/4.5/Facades/netstandard.dll" "$here/PatchDevicePointer.cs"
"$mono" "$out/Patch.exe" "$out/ScheduleOne.Game.dll" "$out/patched.dll" "$u/Managed/UnityEngine" "$plugins" "$p/Library/ScriptAssemblies" "$u/Managed" "$u/MonoBleedingEdge/lib/mono/4.5"
cp "$out/patched.dll" "$plugins/ScheduleOne.Game.dll"
