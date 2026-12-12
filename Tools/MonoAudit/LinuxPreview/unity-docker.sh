#!/usr/bin/env bash
# Runs the licensed Linux Editor container with the host's private paths mounted 1:1.
repo=$(git -C "$(dirname "$0")" rev-parse --show-toplevel) || exit 1
exec docker run --rm -i --hostname unitybox --mac-address 02:42:ac:11:00:42 \
  -v ${PREVIEW_ROOT:?set PREVIEW_ROOT}/unity-lic:/root/.local/share/unity3d -v ${PREVIEW_ROOT:?set PREVIEW_ROOT}/unity-cfg:/root/.config/unity3d \
  -v ${PREVIEW_ROOT:?set PREVIEW_ROOT}:${PREVIEW_ROOT:?set PREVIEW_ROOT} -v "$repo:$repo:ro" \
  unityci/editor@sha256:a23b90ef5e6f25e730d06f72e5d77e3ca4c40610d1ab83e4be85ddcccf6e6646 unity-editor "$@"
