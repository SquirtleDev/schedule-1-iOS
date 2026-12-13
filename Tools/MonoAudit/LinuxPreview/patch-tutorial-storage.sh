#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
u=${PREVIEW_ROOT:?}/tools/unity/Data
p=$(realpath "${1:?Closed staged Unity project}")
test ! -f "$p/Temp/UnityLockfile"
plugins=$p/Assets/Plugins
out=$(mktemp -d "$(dirname "$p")/tutorial-storage.XXXXXXXX")
echo "Backup $out"
cp "$plugins/ScheduleOne.Game.dll" "$out/"
cp "$u/Managed/Unity.Cecil.dll" "$out/"
compiler=("$u/MonoBleedingEdge/bin/mono" "$u/MonoBleedingEdge/lib/mono/4.5/csc.exe" -nologo)
"${compiler[@]}" -target:library -out:"$out/TutorialStorage.dll" "$here/TutorialStorage.cs"
"${compiler[@]}" -out:"$out/Patch.exe" -r:"$out/Unity.Cecil.dll" -r:"$u/MonoBleedingEdge/lib/mono/4.5/Facades/netstandard.dll" "$here/PatchTutorialStorage.cs"
"$u/MonoBleedingEdge/bin/mono" "$out/Patch.exe" "$out/ScheduleOne.Game.dll" "$out/TutorialStorage.dll" "$out/patched.dll" "$u/Managed/UnityEngine" "$plugins" "$p/Library/ScriptAssemblies" "$u/Managed" "$u/MonoBleedingEdge/lib/mono/4.5"
cp "$out/TutorialStorage.dll" "$plugins/"
cp "$out/patched.dll" "$plugins/ScheduleOne.Game.dll"
