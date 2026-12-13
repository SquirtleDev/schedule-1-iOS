# Schedule I offline iOS export

[Build 5 controls and verification](DEVICE_TESTS.md) · The earlier offline report covers build 4.

Unity 2022.3.62f2 exported the ARM64 IL2CPP project on Linux. Xcode 16.4 compiled and linked the Release device build on macOS. The first packaging attempt used the wrong argument order for lipo. After correction, GitHub Actions verified the ARM64 app and Unity framework, the three scene files and ZIP integrity. The unsigned IPA is 761,824,205 bytes. The [release SHA-256](ci/ipa.sha256) matches the checksum from the build. Apple signing and provisioning are required before installation.

All 102 files under `Data/` in the packaged app matched the Xcode export by SHA-256, including 73 files in `Data/Raw/`. The app targets iOS 16.0 or later and uses the bundle identifier `com.monoaudit.privateworld`.

## Delivery

[Unsigned IPA](https://github.com/heyskylo/schedule-1-ios-build/releases/tag/ipa-49040486903-1) · [Xcode export](https://github.com/heyskylo/schedule-1-ios-build/releases/tag/offline-v1)

The [Drive delivery](https://github.com/SquirtleDev/schedule-1-iOS/actions/runs/49042843860) succeeded after OAuth renewal. Drive confirmed the single IPA was 761,824,205 bytes and its SHA-256 matched the release. The previous HTTP 403 scope error is resolved.

## What ran in the Linux editor

- New Game opened Tutorial with Skip Tutorial unchecked. Another Day in Paradise registered, 18 tutorial objective components loaded, the first objective activated, and the game returned to the menu.
- Continue loaded an isolated post-intro save into Main. The player camera rendered the RV. Simulated touches moved the player, rotated the camera, triggered jump and opened and closed the phone. The test used the game's Messages and conversation methods to open Uncle Nelson's message. The normal minute callback completed the reading objective. The save recorded the message as read and the payphone objective as active. The game returned to the menu.
- All 70 active navigation agents in the last Main sample calculated a nearby route. The rain test counted 628 live particles. These are sample checks. Long routes, complete NPC schedules, every effect, and later story outcomes remain unverified.
- The two scene tests finished with exit code zero. No matching failed-load, missing-variable, script exception, shader error or Debug.LogError entries appeared in their final logs. The editor uses a batch-specific frame yield for the game clock. The exported player retains the original frame yields.

## Asset and code checks

| Test | Result |
| --- | --- |
| Scene YAML references | 755 distinct GUIDs in Menu, 6,162 in Main, 2,867 in Tutorial. All resolved |
| Additional serialized YAML files | 10,696 scanned. No unresolved external GUIDs |
| Original game script counts | Counts matched per script in each scene. Includes 203 quest components in Main and 42 in Tutorial |
| Original default save files | All 67 matched the archive and the final Xcode output byte for byte |
| Added tutorial defaults | Four files written by the game in an isolated opening tutorial session. Inventory, appearance, player variables and generic saveables |
| Main business data | All six Hyland Medical object IDs matched the archived default |
| Code inventory | 22,860 type and nontrivial method signatures checked across 87 ScheduleOne namespace groups |
| Native source | Verified generated IL2CPP references for the opening quest callback, conversation, NPC, property and business loaders, local focus events and game clock |

These checks cannot establish that every binary asset, DLL file ID, animation, or game interaction works. The managed code inventory checks signatures and nontrivial bodies. It does not compare the behavior of every method.

## Visual review

The medium rack uses the original metal and wood material slots and tints. The URP conversion reconnects 196 diffuse maps. Fourteen Image curve bindings were repaired across six animations. The LED pattern comes from the original mesh. The camera uses the supplied global bloom and color overrides. The added window-beam geometry and procedural emitter are gone. The mobile pass uses the recovered main-light scattering equation with camera depth and shadows. It does not reproduce the original bilateral filter or local volume blending. The room still looks darker than the supplied reference. The captures use live game time and distinct viewpoints.

## Remaining checks for device testing

- The final export logged 65 shader warnings. Unity flagged 36 original shaders as unsupported on the export GPU, 28 compute sorting warnings concerned older GPU memory limits, and one warning concerned vector truncation in the URP deferred shader. The mobile fog pass compiled four Metal programs without warnings. Test fog, outlines, transparency, shadows, tutorial videos and particle effects on a device.
- Nonfatal runtime diagnostics remain for duplicate manager or NPC registration, invalid cross-region NPC links, parking, audio source availability, UI selection, camera startup and offline services. The archived IDs were preserved. The NPC link warnings warrant checking later relationship and recruitment quests.
- The Linux test did not complete the entire campaign or exercise real iPhone controls. Document picker, keyboard, memory, frame rate, backgrounding and save recovery require testing on a physical device. Online play was outside this test.

## Original shaders flagged by Unity during export

- Custom/ScheduleOneFog
- FX/Glass/Stained BumpDistort
- Hidden/BasicBlit
- Hidden/Beautify2/DepthOnly
- Hidden/Blur
- Hidden/ClearStencil
- Hidden/CorgiGodRays/ApplyGodRays
- Hidden/CorgiGodRays/BilateralBlur
- Hidden/CorgiGodRays/ScreenSpaceGodRays
- Hidden/DepthGrabpass
- Hidden/Dilate
- Hidden/EPO/Fill/Basic/Color fill
- Hidden/EPO/Fill/Basic/Dots
- Hidden/EPO/Fill/Basic/Fresnel
- Hidden/EPO/Fill/Basic/Interlaced
- Hidden/EPO/Fill/Utils/Empty fill
- Hidden/EPO/Fill/Utils/Fill mask
- Hidden/Edge dilate
- Hidden/FinalBlit
- Hidden/Grabpass
- Hidden/Obstacle
- Hidden/Outline
- Hidden/OutlineMask
- Hidden/PartialBlit
- Hidden/TransparentBlit
- Hidden/VLB_HD_URP_Default
- Hidden/VLB_SD_URP_Default
- Hidden/VolumetricFog2/Blur
- Hidden/VolumetricFog2/DepthOnly
- Hidden/VolumetricFog2/DistantFog
- Hidden/VolumetricFog2/Empty
- Hidden/VolumetricFog2/Noise2DGen
- Hidden/VolumetricFog2/VolumeDebug
- Hidden/ZPrepass
- LiquidVolume/DepthPrePass
- VolumetricFog2/VolumetricFog2DURP
