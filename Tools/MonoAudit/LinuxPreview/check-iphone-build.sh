#!/bin/bash
# Compile and link on a Mac without using signing credentials or installing an app.
set -euo pipefail
cd "$(dirname "$0")"
test -s Xcode/Unity-iPhone.xcodeproj/project.pbxproj
if [[ $(uname -s) != Darwin ]] || ! xcrun --sdk iphoneos --show-sdk-path; then
    echo "This check needs Xcode and the iPhoneOS SDK on macOS." >&2
    exit 2
fi
build=$(mktemp -d "$PWD/DeviceBuild.XXXXXXXX")
echo "Build output in $build"
xcodebuild -project Xcode/Unity-iPhone.xcodeproj -scheme Unity-iPhone \
    -configuration Release -destination 'generic/platform=iOS' \
    -derivedDataPath "$build" CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO \
    build 2>&1 | tee "$build/device-build.log"
test -n "$(find "$build/Build/Products" -type d -name '*.app' -print -quit)"
echo "Unsigned build complete. Select your signing team in Xcode before installing."
