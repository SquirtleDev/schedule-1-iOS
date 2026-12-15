# Private world preview

The working project is in `$PREVIEW_ROOT/world/preview`. It includes Menu, Main and Tutorial. The original ZIP, recovered project, plugin binaries, generated shader and captures stay outside Git. Keep a copy of the workspace before cleaning temporary files. This is a Linux Editor diagnostic, not a signed build.

## Inputs and staging

* `world/ui-base` holds the renamed Game and TMP DLLs from the menu preview before the UI changes. `world/export/ExportedProject/Assets/Plugins` holds the original exported URP assembly and metadata. The preview has already been through the package remapping described in README.md.
* Run `bash Tools/MonoAudit/LinuxPreview/build-world-plugins.sh` to compile into a new private staging directory. The script does not change the open Unity project. With Unity closed, copy the contents of the resulting plugins directory to the preview's Assets/Plugins. Retain the existing Game and TMP meta files. The effects assembly takes the original URP GUID for the custom scripts that remain after remapping. Never install the original URP DLL alongside the package.
* The preview's Assets/PreviewUrp contains an assembly reference to the package's Unity.RenderPipelines.Universal.Runtime assembly and a C# assembly attribute granting ScheduleOne.Effects access to internal renderer members. The original effects used those members from inside URP.
* Run `python3 Tools/MonoAudit/LinuxPreview/restore_defaults.py "$archive" "$PREVIEW_ROOT/world/preview"` to restore and verify the two template directories. The command refuses to overwrite a differing template. It leaves service credentials and user saves alone.
* The reconstructed instancing kernel is in `world/compute/InstancingShader.compute`. Its importer retains the GUID of the Windows asset moved to `world/original-compute`. It implements the original 8 by 8 dispatch, culling checks and four-column append buffer. GPU output parity still requires testing.

## Scene test

With the Editor closed, copy WorldTest.cs into Assets/Editor in the private preview. Use a graphical Editor with Xvfb. The no-graphics player path can crash on keyboard queries. Run from the repository root with PREVIEW_ROOT exported and adequate available RAM. The workspace's graphics.sh wraps unity-docker.sh with a 14 GiB container limit.

```bash
world="$PREVIEW_ROOT/world"
bash "$world/graphics.sh" -batchmode -projectPath "$world/preview" \
  -executeMethod WorldTest.Run -logFile "$world/world-test.log" \
  --burst-disable-compilation -job-worker-count 3 -screen-width 960 -screen-height 540
grep '^WORLD' "$world/world-test.log"
```

The test opens Main directly. It temporarily disables domain and scene reload to reduce peak memory. Exit 2 means the expected scene or active renderers were missing. Exit 3 means no active main camera. Exit 4 means capture failed. The editor overview uses a diagnostic camera. Only main-camera.png comes from the actual main camera. A successful scene test still leaves menu startup, player spawning, save persistence and the iOS build to validate.

## Last direct scene test

The private preview uses a mipmap limit of 3 for all quality levels, and 92 materials use approximate URP Lit replacements. The instancing reference in Main uses importer type 3, fileID 7200000. The original assets are backed up. Run resolve_case_collisions.py on the closed project before the next import if rebuilding from scratch. Use --apply after reviewing the printed pairs. check_scene_guids.py checks the three scene files against the preview's imported metadata.

The graphics3 run entered Play mode, resolved CSMain, and reached frame 1701. The Map, @Managers, EnvironmentManager and UI roots were active in Edit mode and inactive at frames 5 and 1701. There were 68,214 renderers including inactive objects and zero active renderers. No active main camera appeared. The Windows Steam library failed to load. Directly opening Main does not establish whether the normal menu startup path can activate those objects. The Menu route below activates those roots.

## Starting from Menu

Use the preview plugins built by build-world-plugins.sh. The preview changes frame waits only in batch mode. Run `bash Tools/MonoAudit/LinuxPreview/run-new-game.sh` with PREVIEW_ROOT exported. The script prints its isolated test directory. Pass that directory to the same script to test Continue in a fresh mount with a copy of slot 2. Neither run mounts the user's save folder.

For a quick menu input test, run `PRIVATE_QUICK_TAP=1 bash Tools/MonoAudit/LinuxPreview/run-new-game.sh` without a save directory. The test queues touch down and up together on New Game, allows the virtual mouse to process both events and requires exactly one click. It skips the camera capture because temporarily resizing the canvas changes the button coordinates. Batch mode skips the RV visibility check because the editor renders on demand. Check overlay timing on an iPhone during a cold launch.

The Menu test selected New Game, skipped Tutorial, started the local host and client, spawned the player and reached Game loaded. The Main scene had 39,134 active renderers at the sample. SaveManager produced 39 JSON files in slot 2. The first save recorded IntroCompleted as false. Continue accepted the default appearance, completed the intro and saved the player. A second Continue run loaded the new position. The original deferred camera stayed black. WorldForwardCamera selects renderer 2 on Main and Tutorial, with directional shadows and post-processing on. This produced a visible player view and a successful return to Menu. Exit 4 indicates a black camera. Exit 5 indicates the intro timed out. A separate forward.png is diagnostic only. Exit 6 indicates a timeout returning to Menu. Desktop Steam remains unavailable in this environment. NPC and NavMesh warnings still need investigation.

## Private iOS export

Use a separate, closed Unity project copied from the recovered preview without its Library, Temp or Logs. Keep the original ZIP and preview intact. The staging script requires ffmpeg, ffprobe and the recovery virtual environment with UnityPy. Set UNITYPY_PYTHON to override that interpreter.

```bash
d=Tools/MonoAudit/LinuxPreview
bash "$d/stage-world-ios.sh"
# Use the printed overlay directory and a separate, private project copy.
bash "$d/install-ios-overlay.sh" "$overlay" "$ios_project"
bash "$d/export-world-ios.sh" "$ios_project"
```

The overlay builds from the supplied Mono assembly and installs the native save picker instead of the desktop file dialogs. It does not apply the batch timing patch. It also checks Tutorial against the original level2 before dropping 30 empty records. The two MP4s retain the original H.264 frames and use AAC audio. The scene build callback expects two players in Main and three in Tutorial. The original MOVs remain in the project archive. The Linux Editor cannot decode those MOVs.

The iPhone export uses Metal, ARM64, IL2CPP, a private placeholder bundle identifier, streamed mipmaps with native RV and bungalow resolution and iOS 16. The output directory contains editor.log. Require a successful build, the WORLD Xcode project exported log entry and a nonempty Xcode/Unity-iPhone.xcodeproj/project.pbxproj. An Xcode project still requires a Mac, an appropriate signing team and device testing. Check shader compatibility, the native picker, platform services, controls and memory on device. Keep exports and logs private.

## Rendering and packaging checks

The private world/compute directory contains the reconstructed source files. Keep those files with the game data. For fresh staging, install imagecodecs and numpy in world/codec or the Python environment. The installer uses the same Editor VFX source, converts the four BC6H/BC7 menu lightmaps to RGBAHalf/RGBA32 with all mip levels, and patches the two buffer count bindings needed by Metal. The Windows-only generated particle shaders are backed up outside Assets. Weather, sky and other effects are incomplete.

WorldTouchPad uses the original Gamepad control scheme. The player test uses a Unity Touchscreen with two synthetic contacts. InputSystem.Update is called only from the Editor probe to advance input in the unfocused batch player. The test checks both analog sticks, actual player displacement, camera rotation, release and the south button. It writes camera.png from Camera.main without the on-screen GUI. The touch layer and camera adaptation are included in iOS. The synthetic events and batch timing changes are excluded.

After a successful export use Python 3.11 or newer to verify the Xcode project and create a private ZIP. The first argument is the new output directory containing editor.log and Xcode.

```bash
python3 Tools/MonoAudit/LinuxPreview/package-world.py "$private_output" "$destination/Schedule-RV.zip"
```

The archive includes DEVICE.txt as README.txt and the unsigned Mac build check. Keep these local. Do not send game assets or ZIPs to public CI. The Linux tests establish game startup, persistence and simulated inputs. Device touch handling, native linking, platform services, performance and signing still require verification.

## Local platform and rendering

The private overlay keeps SteamManager in its disconnected state and routes text entry to the device keyboard. The game uses TempPlayer for offline saves. Online lobbies and the Steam overlay are unavailable. Use fresh assemblies for the overlay. Keep the original desktop files separate.

The graphics staging scripts replace the sky, cloud and open-ocean shaders, restore foliage cutouts and disable the renderers on 1,376 empty-material navigation helpers in Main. The navigation objects remain active. To check for regressions, compare exterior.png, interior.png and town.png in the test output under TVGS. The exterior pink pixel count dropped from 127,017 to 24. The town and interior counts were zero. The test only checks selected views, and bright pink can also be deliberate. Particle effects, lighting and some surface materials still need visual checks on the target device.

## Pine trees and lighting

The 8-bit PNG copies of TreeInstanceData_Pos and TreeInstanceData_Rot cannot represent the signed world coordinates. stage-forest.py reads the two original RGBAFloat maps from resources.assets and checks all 2,604 populated records. WorldForest submits the recovered matrices through Unity's instanced mesh API. The distant tree shader chooses one of 32 views from the original atlas. The mobile camera uses a dedicated grading volume, HDR, soft sun shadows, local light shadows and exponential distance fog. The replacement fog and grading are approximations.

The fixed camera test writes exterior.png and unshadowed.png in the same frame. The first run with the complete forest had 111,861 pixels differing by over 10 levels in at least one RGB channel between those two views. The active URP asset reported 115 meters of shadow distance. Check the matching images in addition to the pink-pixel counts. In the Linux test the same 79 skipped particle system messages and 15 navigation agent warnings occurred before and after the forest changes. These counts refer to messages across the test, not unique objects.

The device export uses BuildOptions.None. Keep the editor save separate because the Linux Editor also executes debug startup commands. The preview mounts the editor's Windows Forms library read-only for assembly resolution. iOS uses the native save picker.

## Effects and agent startup

Run stage-effects.py on a closed private copy after stage-forest.py. The iOS overlay calls it automatically. For a separate closed Linux test copy, run the following from the repository root before run-new-game.sh.

```bash
d=Tools/MonoAudit/LinuxPreview
python3 "$d/stage-effects.py" "$PREVIEW_ROOT/world/preview"
```

The staging script writes backups outside Assets. It keeps the original event, parameter and CPU spawner data from nine VisualEffect assets and replaces their unportable GPU tasks with native particle rendering. DeviceEffects follows the source object and spawner state. This is a reduced effects implementation. Check the different weather states, storms, vehicle smoke, splashes and umbrella effects on device. The diagnostic rain test is editor-only.

DeviceAgent waits for a position on the matching navigation mesh at startup. The test asks each active agent to calculate a nearby route without changing its destination. On the tested save the 62 active agents all calculated complete paths. The number of active agents can change during play. The latest run produced 553 live rain particles, zero invalid VFX messages, zero agent creation failures and zero managed exceptions. It saved and exited to the menu successfully. A single test does not cover every schedule or weather transition.

## Data loading and scene checks

On closed private copies, fix-properties.sh preserves a backup and assigns business defaults to BusinessesLoader. The local profile uses TempPlayer. Focus changes feed the original overlay events when Steam is disconnected. stage-interior.py resolves the debug startup command against Stan Carney's NPC record. repair-ui-animation.py reconnects six animation clips to the installed UGUI Image component.

Run the following checks after Unity imports the project. The first command checks YAML asset references. The second compares component counts by script with the three supplied levels and verifies both sets of default saves. StoryAudit.cs uses Unity.Cecil to compare type and nontrivial method signatures in Assembly-CSharp.dll against the staged Game and Effects DLLs. None of these checks verifies story outcomes.

```bash
d=Tools/MonoAudit/LinuxPreview
python3 "$d/check_scene_guids.py" "$project" --dependencies
"$PREVIEW_ROOT/run1/particle-metal/python/bin/python" "$d/scene-content.py" "$PREVIEW_ROOT/world/game/Schedule I/Schedule I_Data" "$project"
PRIVATE_TUTORIAL=1 bash "$d/run-new-game.sh"
```

## RV interior

The private overlay maps the recovered diffuse textures for 196 URP materials, including the medium rack’s wood and metal. It maps the desktop diffuse slots to URP, restores tint and tiling, and preserves local texture resolution. The LED face uses its recovered mesh and emission values. No additional window mesh is required. DeviceMist integrates the main-light sampling equation from the supplied Corgi screen-space pass using the global profile. The mobile pass does not reproduce the desktop bilateral filter or local volume blending.

NewGameTest uses a floating-point camera target for the fixed shots and resolves it to sRGB after tone mapping. interior.png and counter.png use the saved time of day. side-sun.png is a separate editor lighting test at an alternate sun angle. The test restores the light in a finally block and never saves the alternate orientation. These checks are excluded from the iOS player.

## Tutorial and opening quest regression

The original tutorial contains a persistence host that duplicates the menu host. Unity destroys the duplicate during the transition. The tutorial staging script moves the existing generic save manager component to the local variables host and restores missing shared and inventory variable definitions from Main. TutorialStart refreshes the eight road and shape splines before their first generator update. The recurring Making the Rounds event waits for the tutorial quest to register.

The supplied tutorial has 27 JSON records. Four additional defaults come from the game’s own save writer during the opening objective in an isolated tutorial run. The installer copies only inventory, appearance, variables and generic saveables. It checks for starter inventory and untouched tutorial hints. No player progression or existing save is copied into the game defaults. To reproduce them on a new private workspace, run the isolated tutorial on the prepared preview with the original defaults first. Pass that run directory to install-tutorial-defaults.py as its second argument and the closed project as its first. Run the tutorial again after installation.

The Linux batch-only yield adjustment includes the game clock. The player retains the original frame yields. The test drives the virtual gamepad through touch, opens the messages app through its game API and invokes the same conversation action as a click. It does not set quest state. Use an isolated post-intro test save with the first message still unread.

```bash
d=Tools/MonoAudit/LinuxPreview
PRIVATE_TUTORIAL=1 bash "$d/run-new-game.sh"
PRIVATE_READ_STORY=1 PRIVATE_RV_ONLY=1 bash "$d/run-new-game.sh" "$intro"
python3 "$d/check-story.py" "$PREVIEW_ROOT/world/game/Schedule I/Schedule I_Data" "$tutorial_run" "$story_run"
```

Each run prints its own directory. Keep the two outputs separate. The check compares all Hyland Medical object IDs with the archived default and verifies the message and next objective in the newly written save. The arrival image is from the actual player camera before movement. A detached camera used after movement can intersect the local avatar. Use the player view for visual review.
