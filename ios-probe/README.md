# iPhone build and signing probe

This standalone probe exercises GitHub Actions, ARM64 iPhone compilation, Apple signing, installation, and an offline launch check. The app displays a tap counter that persists across launches. It uses iOS 16 as its minimum deployment target. It contains no game assets and doesn't require any Steam or Unity files.

## Build from Safari

Pushes that change the probe on `codex/ios-build-probe` run the unsigned build. Once the workflow is on the default branch, you can also open **Actions → iOS build probe → Run workflow** in GitHub. Leave **signed** off for the initial manual build. The unsigned run compiles for the iPhone SDK, checks ARM64, and prints the Mach-O platform information.

## Sign and install on a registered iPhone

The signed run assumes an active Apple Developer Program team, an Apple Distribution certificate with its private key exported as a password-protected PKCS#12, and an unexpired iOS Ad Hoc profile for an explicit bundle ID and the target phone's registered UDID. The workflow takes the team and bundle ID from the profile. Set these in **Settings → Secrets and variables → Actions**.

| Repository secret | Value |
| --- | --- |
| `PROBE_SIGNING_P12` | Base64-encoded PKCS#12 |
| `PROBE_SIGNING_PASSWORD` | PKCS#12 password |
| `PROBE_AD_HOC_PROFILE` | Base64-encoded Ad Hoc provisioning profile |

If the team hasn't issued a distribution identity, the Apple Developer portal can register a certificate from a CSR and create the profile. A private key and CSR can be generated with OpenSSL in a shell controlled from the phone, and OpenSSL can combine the issued certificate and private key into the PKCS#12. Keep the private key in your possession and use repository secrets for CI.

Run the workflow with **signed** enabled. It archives, exports, inspects the IPA, verifies its code signature, and saves it as a GitHub Actions artifact. For a stock iPhone Ad Hoc install, use an HTTPS-hosted distribution manifest and IPA reachable by the device's installer. The downloaded GitHub Actions ZIP is a build handoff. Use protected or expiring HTTPS access supported by your delivery method. An App Store Connect/TestFlight upload is a separate export and delivery path with its own signing and app record.

On the phone, install, launch, tap once, then force quit. Enable Airplane Mode with Wi-Fi off and relaunch. A passing check shows the incremented counter and lets you tap again offline. Record the iPhone model, iOS version, workflow run, commit, and IPA SHA-256.

## Optional local input check

Run the following in iSH with Python 3 installed and both files accessible there.

```sh
python3 ios-probe/check-inputs.py /path/to/GameAssembly.dll /path/to/global-metadata.dat
```

This reports the Windows DLL's machine type and reads the standard IL2CPP metadata magic and version. A recognized header does not identify the exact Unity editor version, confirm both files came from the same Steam build, or verify Cpp2IL compatibility. Keep the files together from the same authorized installation and keep them on the phone.

## Schedule I feasibility

- **Native iOS build from the Unity project.** An authorized Unity project with its scenes, assets, serialized settings, package versions, scripts, and native dependencies is the viable native path. Build Unity's iOS target on a licensed cloud macOS runner, adapt inputs and unsupported platform plugins, and archive the exported Xcode project with iOS signing. Verify Metal graphics, touch, save and resume, and every offline dependency on hardware.
- **Windows IL2CPP artifacts.** The Windows executable code in `GameAssembly.dll` depends on the Windows ABI and runtime. Cpp2IL dummy assemblies represent recovered type and member information. Analysis output may include inferred code with gaps, and recoveries don't supply the Unity project or its platform integrations. An ARM64 compiler can build iOS sources for the phone. The Steam DLL remains a Windows binary even if its machine type is ARM64. [Cpp2IL release notes](https://github.com/SamboyCoding/Cpp2IL/releases/tag/2022.1.0-pre-release.21)
- **Local compatibility.** UTM SE is a stock-iOS option for checking whether a guest OS can run. Its interpreter, plus the need for a working 3D graphics path and any required official Steam components, makes it a poor candidate for playable Schedule I. Other Wine-based options also require an x86-64 translation and graphics path on iOS. A harmless guest workload can validate boot or basic graphics, but Schedule I performance needs an actual device test. External streaming requires a host and does not meet local play. [UTM](https://github.com/utmapp/UTM#utm-se)

Reference documentation for delivery is available from Apple. [Distributing to registered devices](https://developer.apple.com/documentation/xcode/distributing-your-app-to-registered-devices) · [TestFlight](https://developer.apple.com/testflight/)
