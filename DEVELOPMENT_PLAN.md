# Nightshift Market development plan

The recoverable baseline is commit `12fb298` on `codex/relay-coastal-expansion`. The rebuild lives on `codex/nightshift-rebuild`.

## Audit

The default branch contains a README and experimental workflows. The expansion branch contains a working Xcode project, a Swift package for the simulation, native SwiftUI screens, a Metal-backed SceneKit scene, original generated models and sound, simulator tests, and an optional Ad Hoc export. There is no Unity project, package manifest for Unity, or native Windows dependency. The old analysis workflows assume proprietary game files and have no role in building this project. The existing iPhone workflow and optional signing export are useful starting points. The previous campaign and user defaults are associated with a different game.

## Implementation order

1. Replace the campaign with a deterministic clock, fictional products, transactional inventory, timed processing and packing, offers, deliveries, and an economic ledger.
2. Connect the simulation to a mobile phone interface, world locations, property storage and layouts, employee automation, a narrative onboarding sequence, and recoverable saves.
3. Verify the full gameplay route in unit tests and the mobile interface in the simulator. Inspect the output bundle and screenshots.
4. Profile and verify on a signed physical device, then expand the town, vehicle controls, and audiovisual content against the gaps tracked in KNOWN_ISSUES.md.
