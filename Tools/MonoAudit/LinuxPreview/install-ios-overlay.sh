#!/usr/bin/env bash
# Install only in a closed private iOS project. Preserve plugin and scene GUIDs.
set -euo pipefail
umask 077
stage=$(realpath "${1:?Pass overlay path}")
project=$(realpath "${2:?Pass private iOS project copy}")
preview=$(realpath "${PREVIEW_ROOT:?}/world/preview")
assets="$project/Assets"
[[ "$project" != "$preview" && ! -e "$project/Temp/UnityLockfile" ]]
for path in Editor/{WorldIOSBuild,TutorialMediaBuild,FogBuildCleanup,WorldScenePreparation}.cs DeviceLifetime.cs StreamingTutorial.cs \
    StreamingAssets/TutorialMedia/{pickup,search}.mp4 Scenes/Tutorial.unity \
    Plugins/{PrivateIOS.SavePicker,ScheduleOne.Game,ScheduleOne.Effects}.dll Plugins/iOS/ScheduleDocumentPicker.mm; do
    test -s "$stage/$path"
done
test -s "$assets/Scenes/Tutorial.unity.meta"
for dll in ScheduleOne.Game ScheduleOne.Effects; do
    cmp "$assets/Plugins/$dll.dll.meta" "$stage/Plugins/$dll.dll.meta"
done
backup=$(mktemp -d "$(dirname "$project")/before-overlay.XXXXXXXX")
echo "Backup: $backup"
cp -a "$assets/Scenes/Tutorial.unity" "$assets/Plugins" "$backup/"
for file in "$assets/Plugins/Ookii.Dialogs.dll"{,.meta}; do
    if [[ -f "$file" ]]; then mv "$file" "$backup/"; fi
done
cp -a "$stage"/{Plugins,Editor,StreamingAssets,StreamingTutorial.cs,DeviceLifetime.cs,Scenes} "$assets/"
cp "$(dirname "$0")/WorldForwardCamera.cs" "$(dirname "$0")/WorldTouchPad.cs" "$assets/"
python3 "$(dirname "$0")/stage-compute.py" "$project" "$PREVIEW_ROOT/tools/unity/Data" "$PREVIEW_ROOT/world/compute"
bash "$(dirname "$0")/metal-counts.sh" "$stage/Plugins/ScheduleOne.Game.dll" "$assets/Plugins/ScheduleOne.Game.dll"
PYTHONPATH="$PREVIEW_ROOT/world/codec:${PYTHONPATH:-}" python3 "$(dirname "$0")/convert-lightmaps.py" "$project"
python3 "$(dirname "$0")/clean-prefabs.py" "$project"
bash "$(dirname "$0")/local-platform.sh" "$project"
python3 "$(dirname "$0")/stage-graphics.py" "$project"
python3 "$(dirname "$0")/hide-bake-geometry.py" "$project"
python3 "$(dirname "$0")/stage-clouds.py" "$project"
python=${UNITYPY_PYTHON:-"$PREVIEW_ROOT/run1/particle-metal/python/bin/python"}
"$python" "$(dirname "$0")/stage-forest.py" "$PREVIEW_ROOT/world/game/Schedule I/Schedule I_Data" "$project"
python3 "$(dirname "$0")/stage-effects.py" "$project"
bash "$(dirname "$0")/fix-properties.sh" "$project"
"$python" "$(dirname "$0")/stage-interior.py" "$project" "$PREVIEW_ROOT/world/game/Schedule I/Schedule I_Data"
python3 "$(dirname "$0")/repair-ui-animation.py" "$project"
python3 "$(dirname "$0")/stage-tutorial-data.py" "$project"
if [[ -f "$PREVIEW_ROOT/world/tut-seed-flow" ]]; then
    python3 "$(dirname "$0")/install-tutorial-defaults.py" "$project" "$(cat "$PREVIEW_ROOT/world/tut-seed-flow")"
fi
python3 "$(dirname "$0")/repair-generators.py" "$project"
