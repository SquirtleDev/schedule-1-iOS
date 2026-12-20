#!/usr/bin/env bash
# Update a closed, previously staged project without redoing the caret patch.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
u=${UNITY_DATA:-${PREVIEW_ROOT:?}/tools/unity/Data}
p=$(realpath "${1:?Closed staged Unity project}")
test ! -f "$p/Temp/UnityLockfile"
plugins=$p/Assets/Plugins
out=$(mktemp -d "$(dirname "$p")/submit.XXXXXXXX")
echo "Backup $out"
cp "$plugins/Unity.TextMeshPro.dll" "$u/Managed/Unity.Cecil.dll" "$out/"
m="$u/MonoBleedingEdge"
"$m/bin/mono" "$m/lib/mono/4.5/csc.exe" -nologo -out:"$out/PreviewUI.exe" \
    -r:"$out/Unity.Cecil.dll" -r:"$m/lib/mono/4.5/Facades/netstandard.dll" "$here/PreviewUI.cs"
"$m/bin/mono" "$out/PreviewUI.exe" --submit "$out/Unity.TextMeshPro.dll" "$out/patched.dll" \
    "$plugins" "$p/Library/ScriptAssemblies" "$u/Managed/UnityEngine" "$u/Managed" "$m/lib/mono/4.5"
cp "$out/patched.dll" "$plugins/Unity.TextMeshPro.dll"
