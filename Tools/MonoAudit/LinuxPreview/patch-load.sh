#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
u=${UNITY_DATA:-${PREVIEW_ROOT:?}/tools/unity/Data}
p=$(realpath "${1:?Closed staged Unity project}")
test ! -f "$p/Temp/UnityLockfile"
plugins=$p/Assets/Plugins
out=$(mktemp -d "$(dirname "$p")/load12.XXXXXXXX")
echo "Backup $out"
cp "$plugins/ScheduleOne.Game.dll" "$u/Managed/Unity.Cecil.dll" "$out/"
m="$u/MonoBleedingEdge"
compiler=("$m/bin/mono" "$m/lib/mono/4.5/csc.exe" -nologo)
"${compiler[@]}" -target:library -out:"$out/LoadBridge.dll" "$here/LoadBridge.cs" "$here/LanBridge.cs"
"${compiler[@]}" -out:"$out/PatchLoad.exe" -r:"$out/Unity.Cecil.dll" -r:"$m/lib/mono/4.5/Facades/netstandard.dll" "$here/PatchLoad.cs"
"$m/bin/mono" "$out/PatchLoad.exe" "$out/ScheduleOne.Game.dll" "$out/LoadBridge.dll" "$out/patched.dll" "$u/Managed/UnityEngine" "$plugins" "$p/Library/ScriptAssemblies" "$u/Managed" "$m/lib/mono/4.5"
cp "$out/LoadBridge.dll" "$plugins/"
if test -s "$out/patched.dll"; then cp "$out/patched.dll" "$plugins/ScheduleOne.Game.dll"; fi
"${compiler[@]}" -out:"$out/PatchRecovery.exe" -r:"$out/Unity.Cecil.dll" -r:"$m/lib/mono/4.5/Facades/netstandard.dll" "$here/PatchRecovery.cs"
"$m/bin/mono" "$out/PatchRecovery.exe" "$plugins/ScheduleOne.Game.dll" "$out/recovered.dll" "$u/Managed/UnityEngine" "$plugins" "$p/Library/ScriptAssemblies" "$u/Managed" "$m/lib/mono/4.5"
if test -s "$out/recovered.dll"; then cp "$out/recovered.dll" "$plugins/ScheduleOne.Game.dll"; fi
"${compiler[@]}" -out:"$out/PatchLan.exe" -r:"$out/Unity.Cecil.dll" -r:"$m/lib/mono/4.5/Facades/netstandard.dll" "$here/PatchLan.cs"
"$m/bin/mono" "$out/PatchLan.exe" "$plugins/ScheduleOne.Game.dll" "$out/LoadBridge.dll" "$out/lan.dll" "$u/Managed/UnityEngine" "$plugins" "$p/Library/ScriptAssemblies" "$u/Managed" "$m/lib/mono/4.5"
if test -s "$out/lan.dll"; then cp "$out/lan.dll" "$plugins/ScheduleOne.Game.dll"; fi
