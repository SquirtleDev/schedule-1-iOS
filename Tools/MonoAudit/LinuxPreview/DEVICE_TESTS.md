# iPhone build 6

## Playing in landscape

Use the menu gear to toggle FPS and frame time with Unity memory statistics. Autosave defaults to five minutes and supports one, three, five and ten minutes. Copy Session.log from Documents before relaunching.

Swipe open space to turn. Push the stick fully to sprint. Tap a hotbar slot to equip it. Use the hand for nearby interaction or primary action and hold the eye for secondary action. Tap jump or hold it to crouch. In a vehicle use the pedal ends for forward and reverse. Tap the top center to pause or go back. Use a finger directly on inventories and task screens.

Pause and tap Edit to move buttons, resize them or adjust opacity. Choose On foot or Driving to edit each layout. Done saves the layout. Reset restores the defaults. The artwork is fixed.

## Staging after the offline export setup

Run these commands once in a closed staging copy after the earlier offline patches. PREVIEW_ROOT must point to the existing editor workspace. Keep a separate Linux test project with the editor timing overlay.

```bash
bash patch-tutorial-storage.sh "$project"
bash patch-device-pointer.sh "$project"
python3 stage-device-fixes.py "$project"
```

The save patch checks for a loaded slot and seeds its TutorialProgress directory from DefaultTutorialSave on first use. Later loads use that slot's checkpoint. The main slot retains its original world and tutorial transition flag. The device pointer intercepts the two game pointer getters during a touch drag and the queued release. Loading animations use unscaled time.

Use an isolated editor save for testing. Run `PRIVATE_TUTORIAL=1 bash run-new-game.sh` and then `PRIVATE_TUTORIAL=1 bash run-new-game.sh "$firstRun"`. The second invocation copies the first run's slot into another isolated directory and presses Continue. Run `python3 check-tutorial-save.py "$firstRun" "$secondRun"` to check the persisted data and touch results.

To exercise a real item transfer, run `PRIVATE_TUTORIAL=1 PRIVATE_RACK=1 bash run-new-game.sh "$firstRun"`. The test reads the rack position and slot bounds. It sends touches through the virtual stick, camera, Use button and cursor. It checks the resulting inventory without directly assigning items or setting quest progress.

Run `python3 check-tutorial-save.py "$firstRun" "$rackRun" --rack` to compare inventory, position, rotation and quest identity across the two saves.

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
