#!/usr/bin/env bash
set -euo pipefail
umask 077

: "${RELAY_SIGNING_P12:?Set RELAY_SIGNING_P12 to a base64 PKCS#12}"
: "${RELAY_SIGNING_PASSWORD:?Set the PKCS#12 password}"
: "${RELAY_AD_HOC_PROFILE:?Set RELAY_AD_HOC_PROFILE to a base64 Ad Hoc profile}"

scratch_dir=$(mktemp -d "${RUNNER_TEMP:?Run on a GitHub-hosted macOS runner}/relay-signing.XXXXXX")
keychain="$scratch_dir/relay.keychain-db"
profile_path=
cleanup() {
    security delete-keychain "$keychain" >/dev/null 2>&1 || true
    if [[ -n "$profile_path" ]]; then
        rm -f "$profile_path"
    fi
    rm -rf "$scratch_dir"
}
trap cleanup EXIT

printf '%s' "$RELAY_SIGNING_P12" | base64 -D > "$scratch_dir/certificate.p12"
printf '%s' "$RELAY_AD_HOC_PROFILE" | base64 -D > "$scratch_dir/relay.mobileprovision"
security cms -D -i "$scratch_dir/relay.mobileprovision" > "$scratch_dir/profile.plist"

# Generate export options and emit the UUID, Team ID, and explicit bundle ID.
python3 - "$scratch_dir" > "$scratch_dir/settings" <<'PY'
from datetime import datetime, timezone
from pathlib import Path
import plistlib
import re
import sys

root = Path(sys.argv[1])
with (root / "profile.plist").open("rb") as file:
    profile = plistlib.load(file)

entitlements = profile["Entitlements"]
if not profile.get("ProvisionedDevices") or entitlements.get("get-task-allow") is not False:
    raise SystemExit("Use an Ad Hoc distribution profile with registered iPhones.")
if "iOS" not in profile.get("Platform", []):
    raise SystemExit("The profile must support iOS.")
if profile["ExpirationDate"].replace(tzinfo=timezone.utc) <= datetime.now(timezone.utc):
    raise SystemExit("The provisioning profile has expired.")
uuid = profile["UUID"]
team = profile["TeamIdentifier"][0]
prefix, _, bundle_id = entitlements["application-identifier"].partition(".")
if (
    prefix not in profile["ApplicationIdentifierPrefix"]
    or not re.fullmatch(r"[A-Fa-f0-9-]{36}", uuid)
    or not re.fullmatch(r"[A-Z0-9]{10}", team)
    or not re.fullmatch(r"[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+", bundle_id)
):
    raise SystemExit("Use an Ad Hoc profile with an explicit bundle ID.")

with (root / "ExportOptions.plist").open("wb") as file:
    plistlib.dump({
        "method": "release-testing",
        "signingStyle": "manual",
        "signingCertificate": "Apple Distribution",
        "teamID": team,
        "provisioningProfiles": {bundle_id: uuid},
        "thinning": "<none>",
    }, file)
print(uuid, team, bundle_id)
PY
read -r profile_uuid team_id bundle_id < "$scratch_dir/settings"

keychain_password=$(openssl rand -hex 24)
security create-keychain -p "$keychain_password" "$keychain"
security unlock-keychain -p "$keychain_password" "$keychain"
security list-keychains -d user -s "$keychain"
security import "$scratch_dir/certificate.p12" -k "$keychain" \
    -P "$RELAY_SIGNING_PASSWORD" -T /usr/bin/codesign -T /usr/bin/security
security set-key-partition-list -S apple-tool:,apple: -s -k "$keychain_password" "$keychain"
unset RELAY_SIGNING_P12 RELAY_SIGNING_PASSWORD RELAY_AD_HOC_PROFILE keychain_password

profile_dir="$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"
mkdir -p "$profile_dir"
profile_path="$profile_dir/$profile_uuid.mobileprovision"
cp "$scratch_dir/relay.mobileprovision" "$profile_path"

xcodebuild -version
xcodebuild -project BreakwaterRelay/Relay.xcodeproj -scheme Relay -configuration Release \
    -destination 'generic/platform=iOS' -archivePath "$scratch_dir/Relay.xcarchive" \
    CODE_SIGN_STYLE=Manual CODE_SIGN_IDENTITY='Apple Distribution' \
    "DEVELOPMENT_TEAM=$team_id" "PRODUCT_BUNDLE_IDENTIFIER=$bundle_id" \
    "PROVISIONING_PROFILE_SPECIFIER=$profile_uuid" archive
xcodebuild -exportArchive -archivePath "$scratch_dir/Relay.xcarchive" \
    -exportPath "$RUNNER_TEMP/relay-export" -exportOptionsPlist "$scratch_dir/ExportOptions.plist"

shopt -s nullglob
ipa_files=("$RUNNER_TEMP/relay-export/"*.ipa)
[[ ${#ipa_files[@]} -eq 1 ]] || { echo 'Expected exactly one IPA.' >&2; exit 1; }
ipa="${ipa_files[0]}"
ditto -x -k "$ipa" "$scratch_dir/unpacked"
app="$scratch_dir/unpacked/Payload/Relay.app"
codesign --verify --deep --strict "$app"
xcrun lipo "$app/Relay" -verify_arch arm64
test -s "$app/embedded.mobileprovision"
test "$(/usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$app/Info.plist")" = "$bundle_id"
shasum -a 256 "$ipa"
