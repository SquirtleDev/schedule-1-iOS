# iPhone v0.4.7.8, build 12

## Playing in landscape

Open the translucent gear from Home or Pause. Device settings include the FPS counter, frame time, Unity memory, autosave interval, screen fit, render scale, target FPS, controller visibility and Rotate screen. Horizontal keeps the original in-game phone orientation. Vertical keeps the handset upright and fits wide apps inside it. Autosave defaults to five minutes. Copy Session.log from Documents before relaunching.

The screen fit choices are full screen, safe area, 16:9 and 18:9. The camera viewport changes independently of render scale. The overlay controls stay inside the safe area. Lower render scale for less GPU work. Target FPS ranges from 15 to 120. The display, device power settings, temperature and workload can limit the actual rate.

Pressed controls highlight green. Swipe open space to turn. Push the stick fully to sprint. Tap a hotbar slot to send its number key, including while moving. Tap an equipped slot again to put the item away. The hand appears over a valid interaction. Tap the hammer for a left click to place an item. Hold the fist to holster an equipped item and punch. The bullet fires, the crosshair aims and the eye toggles character view. Tap the backpack for inventory. Use the down arrow to descend ladders or crouch on foot. When driving, steer and accelerate or reverse with the stick. The long arrow pad adjusts camera pitch. The light controls headlights and the door exits the car.

Tap the corner X for Escape, including while a controller hides the other buttons. Use a finger directly on inventories and task screens. While dragging a stack, use a second finger on the minus or plus button to adjust the amount before dropping it. When pouring, drag with one finger and use the tilt buttons with another. Use Fill at a tap.

Controls opens on first launch. Choose On foot or Driving, drag a control, then pinch to resize or use the Size and Opacity sliders. Tap Done to save. Reopen with Settings > Edit controls. The gear also has Fog and Haptics intensity sliders. At 100% vibration uses the strongest supported pulse. The hand also appears for trash bag prompts.

## Staging after the offline export setup

Run these commands once in a closed staging copy after the earlier offline patches. PREVIEW_ROOT must point to the existing editor workspace. Keep a separate Linux test project with the editor timing overlay.

```bash
bash patch-tutorial-storage.sh "$project"
bash patch-device-pointer.sh "$project"
bash patch-mobile.sh "$project"
bash patch-submit.sh "$project"
python3 stage-effects.py "$project" --agents-only
python3 stage-device-fixes.py "$project"
python3 stage-ember.py "$project"
bash patch-load.sh "$project"
python3 stage-v8.py "$project" "$private_reference_directory"
```

Keep the two supplied PNGs outside Git. The staging script accepts Controls11.png and Header8.png or their original attachment filenames.

For a staged build 11, run patch-load.sh then stage-v8.py. For build 10, run patch-submit.sh first. Set UNITY_DATA to the editor Data directory if using the container directly.

To run the editor checks, copy ControlsCheck.cs into the staged Assets/Editor folder and use the following command on a closed private project.

```bash
bash unity-docker.sh -batchmode -nographics -buildTarget iOS -projectPath "$project" -executeMethod ControlsCheck.Run -quit --burst-disable-compilation
```

Check for CHECK12, both CHECK11 messages and no graphics restore mismatch. This covers the actual phone prefab, 18 control centers, Escape hit testing in seven modes and TMP callbacks with and without event data. On hardware, also check placement while moving, the camera pad while steering, every phone app in both modes and repeated town transitions on a 4 GB device. A memory warning should lower the texture streaming budget. After 90 seconds without warnings the budget should recover by 32 MB every 15 seconds.

The save patch checks for a loaded slot and seeds its TutorialProgress directory from DefaultTutorialSave on first use. Later loads use that slot's checkpoint. The main slot retains its original world and tutorial transition flag. The device pointer intercepts the two game pointer getters during a touch drag and the queued release. Loading animations use unscaled time.

Use an isolated editor save for testing. Run `PRIVATE_TUTORIAL=1 bash run-new-game.sh` and then `PRIVATE_TUTORIAL=1 bash run-new-game.sh "$firstRun"`. The second invocation copies the first run's slot into another isolated directory and presses Continue. Run `python3 check-tutorial-save.py "$firstRun" "$secondRun"` to check the persisted data and touch results.

To exercise a real item transfer, run `PRIVATE_TUTORIAL=1 PRIVATE_RACK=1 bash run-new-game.sh "$firstRun"`. The test reads the rack position and slot bounds. It sends touches through the virtual stick, camera, Use button and cursor. It checks the resulting inventory without directly assigning items or setting quest progress.

Run `python3 check-tutorial-save.py "$firstRun" "$rackRun" --rack` to compare inventory, position, rotation and quest identity across the two saves.

The agent-only step assumes the existing effects setup and DeviceAgent script metadata. The iOS export script uses ImageMagick to install the supplied S1 Logo Whiteout artwork in the exported asset catalog. The Xcode build needs this post-export step.

## Build 9 changes

- The touchscreen X sends Escape independently of the crouch and pause bindings. The Linux rack probe used X to close storage before selecting the hotbar and saving.
- The menu restores the character body separately from the root and retries loading the preview when necessary.
- Haptics respond to engine speed, throttle, braking, launch, impacts, sprinting, jump and landing. Use the Haptics and Adaptive triggers settings independently.
- The new menu rendering and haptic effects still need an iPhone check.

## Build 8 verification

- Linux preview passed Continue, rack transfer, holstering, hotbar selection while moving, saved inventory and return to Menu. A separate camera capture showed the clothed avatar beside the RV. That capture excludes immediate-mode overlays. Capturing immediately before the simulated tap doubled its coordinates, so the passing input run used the original separate capture path.
- The version test showed v0.4.7.6 and hid the indicator for v0.4.7.5, v0.4.7.4 and a missing file. The four viewport modes and five render scale selections passed the editor check.
- Xcode compiled and linked ARM64. The downloaded IPA passed its SHA-256 and CRC checks. All 102 Unity data files matched the export, including the 73 Raw files. Both RV maps and the bungalow exterior retained 4096 pixels per side and all 13 mip levels.

- The menu test reads newer, equal and older versions through UnityWebRequest, then removes the fixture to exercise a failed request. The game contacts the public manifest only outside the batch test.
- The display controls default to native scale, full texture detail and normal view distance. Thermal scaling is optional. Texture quality sets the global mip limit for eligible textures. UI textures without mipmaps retain their source resolution. Screen scale changes the entire iPhone framebuffer. Distance changes camera and forest visibility without altering quest, save or NPC state.
- The status strip measures the Saves directory when entering Home. A dash means the device did not report a reading. The thermal description is an iOS state.
- Check on hardware with a controller connected and disconnected. Confirm prompt changes, battery indicators, launch and impact pulses, landing feedback and the prologue light sequence. Inspect the menu avatar, smoking animation, watering marker, road signs and vehicle textures on Metal.

## Build 7 checks and limitations

- An isolated Linux preview continued a tutorial save, walked to the rack and dragged the trimmers into the hotbar. The game equipped them automatically. Tapping the first slot put them away and tapping again equipped them. The next tap selected slot 2 while the stick was held. Horizontal travel was 2.637 units. The original slot was deselected and exactly one pair of trimmers remained in the saved inventory.
- The menu loaded a clothed character from both the tutorial checkpoint and the bundled default. The preview accepted four display modes, five render scales and frame-rate targets from 15 through 120. The initial render scale is 85%. Native resolution textures remain available with a 256 MB streaming budget.
- A separate new game with the prologue skipped played the town intro and reached character creation. The Home, Loading, Intro and Creation captures had no error-colored pixels. The player moved, jumped, opened and closed the phone, saved and returned to Menu. The preview reported 72 active agents bound to navigation data in town and five in the tutorial. The Linux rig probe reported active humanoid animators for the player, Nelson and nearby town NPCs.
- Neither successful preview run logged the device's resolution, audio-source, missing-variable, weather or coroutine continuation failures. The editor reported an attempt to destroy a cached fog material on exit. The iOS scene build has a separate cache cleanup. The town exit exposed a destroyed NPC vending-machine callback. Its coroutine ownership check, the additional teardown checks and the camera scan optimization were added after the preview tests. Collider and UI selection warnings remain.
- The ember adjustment only affects the smoking prop. Test the ember at night and in daylight on a phone. CPU skinning is enabled for iOS. The device-specific pose issue, frame pacing, external camera, tilt controls and physical controller still need a device check. Neither editor flow reproduces the full transition after finishing every prologue objective.

## Build 6 Linux checks

- The isolated Continue run resolved the serialized morning conversation while Nelson still had the unfinished-tasks override. It opened the RV rack, dragged trimmers into the hotbar, equipped them by touch and saved. The saved inventory increased by one set of trimmers. Quest identity, position and rotation passed the comparison. The listener check inspects the argument without firing the event.
- A new game with the prologue skipped reached the intro and character creator. The RV headlight and the creator room lamp both generated hidden meshes using an unsupported VLB shader. The mobile pass suppresses these cones and leaves the spotlights in place. All ten intro captures, the creator, home and loading images had zero pixels above the bright magenta threshold. Use PRIVATE_ISOLATE=1 for renderer isolation in a failing capture.
- After the intro, simulated input moved the player 1.884 units, turned the camera, jumped 0.470 units and opened and closed the phone. The game saved and returned to Menu. The test originally removed its simulated touchscreen before UI teardown, causing pressure-read exceptions. It now leaves the device connected until process exit. This cleanup change still needs a repeat test. A destroyed NPCSignal_UseVendingMachine callback also logged an exception during scene exit.
- The Linux preview reduces background mip levels for the software renderer. The staged iOS project streams mips with a 640 MB budget and no global mip limit. All 1,673 large Texture2D PNG imports allowed the source dimensions. Device memory use remains unmeasured.

## Build 5 Linux baseline

The game opened a tutorial from the menu, wrote a checkpoint, reopened it through Continue and saved the new position and rotation. The first active quest and its ID survived. The second test moved and turned simultaneously, jumped and toggled the phone. The rack test initially opened the storage UI but failed the transfer. With the pointer synchronized to the queued mouse events, it moved one set of trimmers into the hotbar and saved it in slot one. The quest retained its original ID. The original task conditions remain in the game. The menu survey found both title sprites and the runtime material survey found the new skin and liquid shaders. Diagnostic hill views move the camera only after the save. They do not progress the player.

## Still needs verification

- Play through every RV objective, accept all three customer offers and complete the tutorial through the ordinary transition into Main. A restored opening objective does not prove later quests work.
- Check item pickup, drag, split, packaging, inventory, phone, vehicles, controller switching and the layout editor on iPhone. Check persistence after force quitting only after a save finishes.
- Verify lighting under roofs, distant terrain, NPC skin and clothing, player customization, water fill height and the loading screen on Metal. Check memory use and frame time on hardware.
- The mobile fog implementation renders the atmospheric effect in the camera pass. Rendering the original unsupported box surfaces would cover the scene with shader errors. The material replacements approximate the original shaders.

## Build 5 Metal baseline

Unity compiled 12 avatar programs, two liquid programs, four atmosphere programs and two sky programs without warnings. The editor reported 65 other shader warnings, including 36 unsupported shaders such as LiquidVolume/DepthPrePass, 28 Sort threadgroup memory warnings and one URP StencilDeferred truncation. These diagnostics remain relevant to testing on a physical device.

## Build 5 release

[Mac build](https://github.com/heyskylo/schedule-1-ios-build/actions/runs/49062522038) · [Unsigned IPA](https://github.com/heyskylo/schedule-1-ios-build/releases/tag/ipa-49062522038-1)

The ARM64 app and framework compiled and linked. The downloaded IPA is 760,992,234 bytes and reports build 5. All 102 data files, including 73 Raw files, matched the Unity export by SHA-256. The IPA requires signing and provisioning before use on iPhone.

## Build 6 Metal export

Unity exported all three scenes. Metal compiled 12 avatar programs, six face programs and two each for liquid and the beam fallback without warnings. The editor reported 63 shader warnings elsewhere, including 28 Sort threadgroup memory warnings and unsupported desktop passes. These still need device checks.

The final iOS export includes 4096 × 4096 textures with 13 mip levels for the RV exterior, RV interior and bungalow exterior. Both the Unity import and the serialized Texture2D records passed the checks.
