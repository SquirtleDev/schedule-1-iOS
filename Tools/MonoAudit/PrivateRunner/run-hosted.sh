#!/usr/bin/env bash
set -euo pipefail
umask 077
unset GOOGLE_CLIENT_ID GOOGLE_CLIENT_SECRET GOOGLE_REFRESH_TOKEN GOOGLE_DRIVE_TOKEN
unset UNITY_LICENSE UNITY_SERIAL UNITY_EMAIL UNITY_PASSWORD UNITY_LICENSING_SERVER
exec >"$PRIVATE_JOB_DIR/private-pipeline.log" 2>&1
exec "$PRIVATE_PYTHON" -B Tools/MonoAudit/PrivateRunner/run_private.py \
  --unity /Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity \
  --assetripper "$PRIVATE_ASSETRIPPER" --archive "$PRIVATE_JOB_DIR/mono.zip" \
  --work "$PRIVATE_JOB_DIR/work" --stage-ios-save-picker --check-stock-metal --stage-particle-metal --link-ios
