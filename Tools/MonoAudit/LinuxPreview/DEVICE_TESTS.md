# iPhone build 5

## Playing in landscape

Use the left stick for movement. Swipe empty space to turn while holding the stick. Aim at an object to reveal Use. Tap or drag on slots in the inventory. Task and phone screens use a direct pointer. Driving replaces the walking buttons with steering, Gas, Brake, Park and Exit. The touch rings glow green and alternate red and blue in pursuit. Connected controllers with an iOS light also receive color changes.

Tap Edit to move buttons. Dock high or Dock low moves the toolbar out of the way. Select the button before adjusting its size or opacity. HUD opacity affects all buttons. Move speed adjusts stick sensitivity and Look speed adjusts swipe sensitivity. Choose fixed or floating movement, switch between Xbox and PlayStation icons and cycle through control layouts to edit them. Tap Done to save. Reset restores the defaults.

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

## Linux checks

The game opened a tutorial from the menu, wrote a checkpoint, reopened it through Continue and saved the new position and rotation. The first active quest and its ID survived. The second test moved and turned simultaneously, jumped and toggled the phone. The rack test initially opened the storage UI but failed the transfer. With the pointer synchronized to the queued mouse events, it moved one set of trimmers into the hotbar and saved it in slot one. The quest retained its original ID. The original task conditions remain in the game. The menu survey found both title sprites and the runtime material survey found the new skin and liquid shaders. Diagnostic hill views move the camera only after the save. They do not progress the player.

## Still needs verification

- Play through every RV objective, accept all three customer offers and complete the tutorial through the ordinary transition into Main. A restored opening objective does not prove later quests work.
- Check item pickup, drag, split, packaging, inventory, phone, vehicles, controller switching and the layout editor on iPhone. Check persistence after force quitting only after a save finishes.
- Verify lighting under roofs, distant terrain, NPC skin and clothing, player customization, water fill height and the loading screen on Metal. Check memory use and frame time on hardware.
- The mobile fog implementation renders the atmospheric effect in the camera pass. Rendering the original unsupported box surfaces would cover the scene with shader errors. The material replacements approximate the original shaders.

## Metal shader checks

Unity compiled 12 avatar programs, two liquid programs, four atmosphere programs and two sky programs without warnings. The editor reported 65 other shader warnings, including 36 unsupported shaders such as LiquidVolume/DepthPrePass, 28 Sort threadgroup memory warnings and one URP StencilDeferred truncation. These diagnostics remain relevant to testing on a physical device.

## Build 5 release

[Mac build](https://github.com/heyskylo/schedule-1-ios-build/actions/runs/49062522038) · [Unsigned IPA](https://github.com/heyskylo/schedule-1-ios-build/releases/tag/ipa-49062522038-1)

The ARM64 app and framework compiled and linked. The downloaded IPA is 760,992,234 bytes and reports build 5. All 102 data files, including 73 Raw files, matched the Unity export by SHA-256. The IPA requires signing and provisioning before use on iPhone.
