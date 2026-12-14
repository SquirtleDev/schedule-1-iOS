#!/usr/bin/env bash
# Export the prepared private project only. This never uploads a build or game files.
set -euo pipefail
root=${PREVIEW_ROOT:?}
project=$(realpath "${1:?Pass the staged private iOS project path}")
test -f "$project/Assets/Plugins/iOS/ScheduleDocumentPicker.mm"
test -f "$project/Assets/Plugins/PrivateIOS.SavePicker.dll"
test ! -f "$project/Assets/Plugins/Ookii.Dialogs.dll"
test -f "$project/Assets/Editor/WorldIOSBuild.cs"
test -s "$project/Assets/Editor/TutorialMediaBuild.cs"
test -s "$project/Assets/StreamingTutorial.cs"
test -s "$project/Assets/StreamingAssets/TutorialMedia/pickup.mp4"
test -s "$project/Assets/StreamingAssets/TutorialMedia/search.mp4"
test ! -f "$project/Temp/UnityLockfile"
out=$(mktemp -d "$(dirname "$project")/export.XXXXXXXX")
printf 'Private output: %s\n' "$out"
docker run --name "world-ios-${out##*.}" --memory=14g --memory-swap=14g --rm \
    --hostname unitybox --mac-address 02:42:ac:11:00:42 \
    -v "$root/unity-lic:/root/.local/share/unity3d" -v "$root/unity-cfg:/root/.config/unity3d" \
    -v "$project:/private/project" -v "$out:/private/output" -e PRIVATE_WORLD_XCODE=/private/output/Xcode \
    unityci/editor@sha256:a23b90ef5e6f25e730d06f72e5d77e3ca4c40610d1ab83e4be85ddcccf6e6646 \
    unity-editor -nographics -quit -buildTarget iOS -projectPath /private/project \
    -executeMethod WorldIOSBuild.Export -logFile /private/output/editor.log \
    -job-worker-count 3 -overrideMaxTextureSize 0
test -s "$out/Xcode/Unity-iPhone.xcodeproj/project.pbxproj"
python3 "$(dirname "$0")/install-app-icon.py" "$project" "$out/Xcode"
