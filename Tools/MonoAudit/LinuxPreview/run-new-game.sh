#!/usr/bin/env bash
set -eu
root=${PREVIEW_ROOT:?}
world="$root/world"
here=$(cd "$(dirname "$0")" && pwd)
testdir=$(mktemp -d "$world/flow.XXXXXXXX")
mkdir "$testdir/TVGS"
touch "$testdir/TVGS/.isolated"
if [[ $# == 1 ]]; then
    prior=$(realpath "$1")
    [[ "$prior" == "$world"/flow.* && -f "$prior/TVGS/.isolated" ]]
    folder="$prior/TVGS/Schedule I/Saves/TempPlayer/SaveGame_2"
    if [[ ${PRIVATE_TUTORIAL:-0} == 1 ]]; then folder="$folder/TutorialProgress"; fi
    test -f "$folder/Players/Player_0/Player.json"
    test -f "$prior/TVGS/Schedule I/Saves/TempPlayer/SaveGame_2/Metadata.json"
    mkdir -p "$testdir/TVGS/Schedule I/Saves/TempPlayer"
    cp -a "$prior/TVGS/Schedule I/Saves/TempPlayer/SaveGame_2" "$testdir/TVGS/Schedule I/Saves/TempPlayer/"
    touch "$testdir/TVGS/.resume"
fi
echo "$testdir"
test -s "$world/preview/Assets/Plugins/LoadBridge.dll" || { echo "Stage patch-load.sh and stage-v8.py before running the preview" >&2; exit 1; }
cp "$here"/{ControlEditor,LanMenu,LanSession,LanAuthenticator,WorldLoading,RoadDust,DeviceAgent,WorldForest}.cs "$world/preview/Assets/"
cp "$here/DeviceMasks.cs" "$here/NewGameTest.cs" "$here/TouchProbe.cs" "$here/RackProbe.cs" "$world/preview/Assets/Editor/"
cp "$here/WorldForwardCamera.cs" "$here/WorldTouchPad.cs" "$here/DeviceDashboard.cs" "$here/DeviceFeedback.cs" "$here/DeviceMenu.cs" "$here/DeviceSettings.cs" "$here/TutorialStart.cs" "$world/preview/Assets/"
exec docker run --rm --memory=16g --memory-swap=16g --hostname unitybox --mac-address 02:42:ac:11:00:42 \
 -v "$root/tools/unity/Data/MonoBleedingEdge/lib/mono/4.5/System.Windows.Forms.dll:/opt/unity/Editor/Data/NetStandard/compat/2.1.0/shims/netfx/System.Windows.Forms.dll:ro" \
 -e PRIVATE_QUICK_TAP="${PRIVATE_QUICK_TAP:-0}" -e PRIVATE_ISOLATE="${PRIVATE_ISOLATE:-0}" -e PRIVATE_RACK="${PRIVATE_RACK:-0}" -e PRIVATE_READ_STORY="${PRIVATE_READ_STORY:-0}" -e PRIVATE_RV_ONLY="${PRIVATE_RV_ONLY:-0}" -e PRIVATE_TUTORIAL="${PRIVATE_TUTORIAL:-0}" -e PRIVATE_NEW_GAME=1 -v "$root/unity-lic:/root/.local/share/unity3d" -v "$root/unity-cfg:/root/.config/unity3d" \
 -v "$testdir/TVGS:/root/.config/unity3d/TVGS" -v "$root:$root" \
 unityci/editor@sha256:a23b90ef5e6f25e730d06f72e5d77e3ca4c40610d1ab83e4be85ddcccf6e6646 unity-editor \
 -batchmode -projectPath "$world/preview" -executeMethod NewGameTest.Run -logFile "$testdir/editor.log" --burst-disable-compilation -job-worker-count 3
