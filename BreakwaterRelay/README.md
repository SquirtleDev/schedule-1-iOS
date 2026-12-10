# Breakwater Relay

Breakwater Relay is an original, offline iPhone game about rebuilding a flood-damaged harbor. Explore on foot, buy and trade components, run a workshop, and deliver equipment to the clinic, seawater pumps, and radio station. Five sequential contracts finish the story. The district stays open for repeat orders after the last delivery.

## Playing

- Play in landscape. Drag the left pad to walk and the right side to look. Approach a lit marker and tap the site name to interact.
- A supported extended gamepad uses the left stick to move, right stick to look, A to interact, B to back out, X for the logbook, and Y for the map. The D-pad selects menu actions.
- Build the first repair kit using the materials in your starting bag. Read each assignment in the logbook. The district map highlights the destination.
- Dock Supply buys back spare stock. You can rest at the workshop for free materials and extra shifts. Upgrading the bench and hiring Rook increases your capacity per shift.
- Story progress, cargo, credits, workshop upgrades, and position are stored on the device. Pause and return to the title to switch between continuing and starting a new journey.

## Cloud build

The app uses SwiftUI, SceneKit with Metal, and Game Controller on iOS 16 or later. The project has no external package dependencies. The city geometry, signage, and icon are original and bundled with the app.

The Breakwater Relay iOS workflow runs the campaign tests, packages an unsigned ARM64 app, and launches the title and the district on an iPhone simulator. The build artifacts are available from the workflow run. The unsigned artifact is not directly installable on a stock iPhone. Apple signing and a physical-device install, touch, controller, and performance check are separate milestones.
