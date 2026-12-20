# Schedule I iOS v0.4.7.8, build 12

## Investigation

The supplied iOS excerpt ends after a low-memory warning. A warning establishes memory pressure. It does not show the termination reason, a native stack, or a peak footprint. A Linux editor run of the previous build was killed by the OOM killer during LoadingScene. This is separate evidence from a different operating system with software rendering and editor overhead. No iPhone, simulator or Xcode was available.

I inspected the staged game's LoadManager.StartGame and generated LoadRoutine, the load request queue, trash bag prompts, weather mask allocation and teardown, vehicle effects, and the project's scene, terrain and shader files. The loader validates the save and sets IsLoading, opens its loading screen, stops networking, calls cleanup and loads Tutorial or Main using single-scene LoadSceneAsync. Registry cleanup includes player, quest, navigation and property references. Scene activation brings in the authored world. The offline network session and local player start before save requests finish. Nested loaders schedule further work, including NPC data. The game applies player data, runs load callbacks, waits behind the loading screen, closes it and sets IsGameLoaded.

Unity's scene contains linked objects and baked dependencies. Splitting it or moving network registration out of order would require a separate validation pass. The changes preserve activation and gameplay order. Unity may still hold live menu assets until the scene switch. The unused-asset sweep cannot free referenced scene assets. A single expensive request, scene activation or texture upload can still stall. The existing build report identifies textures as the biggest category by packaged size, followed by meshes and audio. Packaged sizes do not measure live allocations. No per-category iOS peaks have been measured.

## Changes by file

All paths are relative to Tools/MonoAudit/LinuxPreview. The list compares against the previous private build.

| File | Purpose |
| --- | --- |
| PatchLoad.cs | Connect the existing loader and bag prompts to the overlay. Guard duplicate starts, protect partial weather teardown and release three remaining volume buffers and two generated texture references. |
| LoadBridge.cs | Keep original request order and ceiling of 50. Yield between requests when a batch has spent about 5 ms. Report loader stages and bag state. |
| LoadBridgeCheck.cs | Run standalone Mono checks for request deadlines, success, failure and cancellation. |
| patch-load.sh | Compile the bridge and patch a closed private staging copy with a backup. |
| WorldLoading.cs | Coordinate the temporary profile, unused asset sweep, stage sampling and restoration. |
| DeviceLight.mm | Read iOS process physical footprint and use heavy device impacts at maximum intensity. |
| DeviceSettings.cs | Coordinate low-memory cleanup, avoid reapplying display preferences mid-load, add Fog, Haptics intensity and Edit controls. |
| DeviceAgent.cs | Spread retries for unbound navigation agents across frames. |
| WorldForest.cs | Read the tree transform byte array once per initialization. |
| WorldForwardCamera.cs | Avoid expensive world camera setup during reduced rendering and scale both fog paths. |
| DeviceMist.shader | Skip sun scattering samples when the sun is hidden. |
| DeviceSky.shader | Increase the sun disc and add a warm halo without raising all scene lights. |
| RoadDust.cs | Emit a bounded trail from moving rear wheels touching terrain in the tutorial. Stock drift effects require wheel slip. |
| DeviceFeedback.cs | Attach tutorial tire dust and apply the intensity setting to haptics. |
| DeviceMenu.cs | Wait for the home panel, fade and RV render before showing overlays, and update the menu version label. |
| DeviceDashboard.cs | Add release notes and version checks, retain the header across submenus and release it on transition. |
| ControlEditor.cs | First-use setup with On foot and Driving tabs, drag, pinch, sliders, reset and persistent Done. |
| WorldTouchPad.cs | Route editor input and show Interact for the equipped trash bag prompt and ongoing actions. |
| stage-v8.py | Install the overlay and version. Ignore constant opaque alpha in four desert texture imports, remove residual rocky sand metallic response and disable gloss on the sandy world base. |
| WorldIOSBuild.cs | Check required sources and bridge and set version and build number. |
| package-world.py | Validate the expected application version and build number. |
| ControlsCheck.cs | Exercise the loading profile round trip alongside the previous controls and submission checks. |
| NewGameTest.cs | Allow slow editor startup, initialize GDK for Linux input under Xvfb and skip rendering probes only on a null graphics device. |
| run-new-game.sh | Include the new scripts and require the patched project. |
| DEVICE.txt | In-app setup and settings instructions. |
| DEVICE_TESTS.md | Staging and test steps. |
| BUILD12.md | Investigation and validation record. |

The archive includes unchanged support files and the two supplied artwork files for staging. The private project also receives generated ScheduleOne.Game.dll and LoadBridge.dll, updated bundleVersion, four texture import settings (sand_redder, sand_redder dark, Gravel_Albedo and T_ground_03_BC), Rocky sand.terrainlayer and sandy world base.mat. No game binaries, saves, license or extracted project are included in the overlay.

## Temporary rendering and diagnostics

The profile uses half-scale URP rendering at most, reduces mip detail where possible, disables shadows, AA, anisotropy, realtime probe updates, soft particles and extra lights, reduces particle raycasts and background loading priority, and suppresses main-camera post-processing. It leaves the UI output resolution alone. It does not rewrite user preferences, switch renderer assets, remove scene objects or force asset destruction on a warning. A separate existing adaptive streaming budget responds to real memory warnings and recovers gradually. Texture quality returns first after load callbacks, followed by the other saved values under the loading screen. Cancellation, manager teardown and return to Menu restore the snapshot. The profile does not rewind a partially loaded save or override the game's own failure handling.

Copy Session.log before another launch. Compare lines beginning with Load for pre-transition, sweep, registry cleanup, scene activation, local spawn, world and NPC requests, completion, restoration and readiness. One-second samples include status and completed or started job count. The MB fields are binary MiB. A negative footprint means unavailable. Unity allocated, reserved, texture and driver counters overlap and must not be added together. For device comparison, repeat the same slot and settings with a cold launch and several returns to Menu. Preserve a matching iOS termination report if the log stops. Check the home overlay during fade, both editor layouts, bagging, fog endpoints, maximum vibration, sunset and rear tire trails on unpaved terrain.

## Installation on the private build 11 project

Close Unity. Keep a backup of the staging project and use the same Unity editor installation as build 11. From the extracted overlay, set UNITY_DATA to the editor Data folder or use the existing PREVIEW_ROOT.

```bash
bash patch-load.sh "$project"
python3 stage-v8.py "$project" ./artwork
```

The overlay requires the existing private staged project. Keep the Editor checks and standalone Mono test outside the player. The release manifest should only be published after a successful IPA build.

## Test evidence

The iOS-targeted C# player compilation passed using Unity's Roslyn compiler and the patched private assemblies. The editor batch checks exited successfully. They exercised repeated graphics profile application and restoration, 18 control centers, Escape in seven contexts, rotation and restoration with the actual phone prefab, and TMP submit with null and real event data. The separate Mono test passed success, failure, disposal and request deadline cases. The patch and staging shell and Python files passed syntax checks. The staged desert terrain has zero metallic and smoothness on all four layers and all four map import settings ignore the constant alpha. These are configuration checks, not a rendered comparison.

The old software-rendered Linux baseline stopped while loading Main. The last observed Linux process high-water mark was 6,525 MiB. A separate null-graphics trial exposed a native Linux GDK crash when querying keyboard prompt names. Initializing GDK in the Linux test runner under Xvfb fixed that issue. The null device skips frame comparison and cannot measure GPU use. It produced warnings about reflection probes, partial convex hulls and an Escape glyph. The isolated test already uses a mip limit of 2. No live saves were used.

The first headless build 12 load reached the menu, selected a fresh slot, skipped the tutorial and began loading Main. The version indicator showed v0.4.7.9 and hid equal, older and offline cases. The display checks exercised four viewports, five render scales and the 15–120 FPS target range. The Linux container was killed for memory pressure before scene activation. The largest observed rise came before any queued save requests. Texture accounting rose from 220 to 2,715 MiB near the end. Unity reports these values even without a graphics device. They cannot establish GPU usage or the cause of the phone crash.

The final profile limits streaming during the covered wait to the smaller of the original project budget and the current budget. It temporarily discards unneeded mips and quarters the allowed concurrent texture reads. It restores these settings after initialization, retaining any newer system pressure response. Among source PNGs at least 1,024 pixels on one side, 1,586 already have mip streaming enabled. The three priority mipmapped RV and bungalow maps retain their full gameplay detail. Large single-level images include font atlases, maps and UI. They were left intact.

## Final results and limits

Both fresh headless runs used the iOS build target in Unity 2022.3.62f2 on Linux with a 6 GiB container limit. Both stopped with Docker OOM events and exit 137 during LoadingScene before the Main activation callback. The final run reached unloading of the previous serialized files. No Unity managed exception was recorded at termination. This test environment has about 7 GiB of available host RAM before launch and no swap. Raising the container limit risks exhausting the shared host.

| Observed measurement in MiB | First headless run | Final headless run |
| --- | ---: | ---: |
| Unity allocated before transition | 1,207 | 1,204 |
| Unity allocated after sweep | 1,074 | 1,070 |
| Unity reserved before transition | 1,725 | 1,723 |
| Unity reserved after sweep | 1,764 | 1,762 |
| Highest sampled Unity allocated | 4,945 | 5,201 |
| Highest sampled Unity reserved | 5,933 | 5,933 |
| Highest sampled texture counter | 2,715 | 2,715 |
| Highest observed Linux Unity process VmHWM | 5,795 | 5,821 |

The final sweep released 134 MiB by Unity's allocation counter, while reserved memory increased by 39 MiB. No peak improvement was demonstrated. The final editor budget was already 256 MiB at transition start and stayed there. The final texture counter reported 361 MiB nonstreaming and zero pending mip requests when total texture accounting reached 2,715 MiB. A streaming budget is not a process memory cap. All these observations precede the save queue. The null device, editor asset serialization, sampling intervals and early termination limit comparisons. Build12-loading.csv includes the measured Unity samples. A blank column means the earlier run lacked that counter.

**Unresolved** — The exact iOS cause and peak footprint remain unknown. World entry failed on this host. A larger isolated test host or physical iPhone is needed to exercise activation and measure the remaining phases. The full scene stays intact. No assets, NPCs or save records were removed to pass the test.

**Unverified** — Actual iPhone launch, van and fade timing, on-device touch gestures and trash pickup, haptic strength, rendered terrain and smoke, camera restoration under live weather, shader and material correctness, player spawn, object and NPC readiness, gameplay frame times, save and reload, repeat menu transitions and long-term memory recovery. No IPA was built or uploaded in this pass.
