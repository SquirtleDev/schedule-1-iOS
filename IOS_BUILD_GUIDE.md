# iOS build guide

## Simulator and device build

Open `BreakwaterRelay/Relay.xcodeproj` in Xcode and choose the shared **Relay** scheme. Use an iPhone simulator to test without signing. The application name in iOS is **Nightshift Market** and the development bundle ID is `com.nightshiftmarket.game`.

```sh
swift test --package-path BreakwaterRelay
xcodebuild -project BreakwaterRelay/Relay.xcodeproj -scheme Relay \
  -configuration Release -destination 'generic/platform=iOS' \
  CODE_SIGNING_ALLOWED=NO ARCHS=arm64 ONLY_ACTIVE_ARCH=NO build
```

The iOS Actions workflow produces an unsigned IPA and landscape simulator screenshots. The unsigned artifact cannot be installed directly on a stock iPhone.

## Registered-device installation

For the optional Ad Hoc job, use an active Apple Developer Program team. Register the iPhone, create an explicit iOS Ad Hoc provisioning profile, and export its matching Apple Distribution certificate and private key as a password-protected PKCS#12. Add the base64 PKCS#12 as `RELAY_SIGNING_P12`, its password as `RELAY_SIGNING_PASSWORD`, and the base64 profile as `RELAY_AD_HOC_PROFILE`.

After the workflow is available on the default branch, dispatch it with **sign** enabled. The exported artifact uses the profile’s explicit bundle ID. Deliver the IPA with an HTTPS Ad Hoc installation manifest or use the team’s established deployment mechanism. Test a fresh offline launch, saved-state restoration, both control modes, and thermal/frame-time behavior on hardware.
