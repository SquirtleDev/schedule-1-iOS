# Breakwater Relay

Breakwater Relay is an original, offline iPhone game about rebuilding a flood-damaged harbor. Explore on foot, buy and trade components, run a workshop, and deliver equipment to the clinic, seawater pumps, and radio station. Twelve sequential contracts across three chapters finish the story. The district stays open for repeat orders after the last delivery.

## Playing

- Play in landscape. The title-screen settings include graphics presets, subtitles, voice, effects, a wider field of view, vertical look inversion, and look speed. Drag the left pad to walk and the right side to look. Approach a lit marker and tap the site name to interact.
- A supported extended gamepad uses the left stick to move, right stick to look, A to interact, B to back out, X for the logbook, and Y for the map. The D-pad selects menu actions.
- Use the workshop menu’s door action to walk around the interior. Use the same menu to return to the street. The run button or controller’s left shoulder button speeds up traversal.
- Build the first repair kit using the materials in your starting bag. Read each assignment in the logbook. The district map highlights the destination.
- Dock Supply buys back spare stock. You can rest at the workshop for free materials and extra shifts. Upgrading the bench and hiring Rook increases your capacity per shift. After hiring Rook, use the workshop menu to delegate an optional delivery. Your story cargo stays reserved.
- Story progress, cargo, credits, workshop upgrades, and position are stored on the device. Pause and return to the title to switch between continuing and starting a new journey.

## Cloud build

The app uses SwiftUI, SceneKit with Metal, and Game Controller on iOS 16 or later. The project has no external package dependencies. The city geometry, signage, icon, soundtrack, and models are original and bundled with the app. The fir, workshop bench, crew, and utility pickup were authored with a reproducible Blender script in `Art/build_models.py`. Dialogue uses iOS system speech with optional subtitles and separate voice and effects toggles.

The Breakwater Relay iOS workflow runs the campaign tests, packages an unsigned ARM64 app, and launches the title, the district, and the workshop interior on an iPhone simulator. The build artifacts are available from the workflow run. The unsigned artifact is not directly installable on a stock iPhone. Apple signing and a physical-device install, touch, controller, and performance check are separate milestones.

## Signed iPhone build

The workflow has an optional Ad Hoc export after the repository's default branch contains the workflow. Register the target iPhone with an active Apple Developer Program team. Create an iOS Ad Hoc profile with an explicit bundle ID for that device and the matching Apple Distribution certificate. Put the base64 PKCS#12 in the Actions secret `RELAY_SIGNING_P12`, its password in `RELAY_SIGNING_PASSWORD`, and the base64 profile in `RELAY_AD_HOC_PROFILE`. Run the workflow manually with **sign** enabled. The signed IPA artifact can be delivered with an HTTPS Ad Hoc installation manifest. The Actions ZIP is the build handoff.

To verify an installed build, start the game in Airplane Mode with Wi-Fi off, finish the first contract with touch controls, close and reopen, and confirm that the next contract is active. Pair an extended gamepad and verify both sticks, site interaction, and menu selection on the phone.
