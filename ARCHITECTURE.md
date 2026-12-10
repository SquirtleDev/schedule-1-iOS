# Architecture

The project is an iOS 16+ SwiftUI and Metal-backed SceneKit application. The Xcode application target and the Swift Package Manager test target compile the same pure Swift rules. Xcode does not need any third-party package or Unity license.

| Area | Source | Responsibility |
| --- | --- | --- |
| Simulation | `Sources/RelayCore/Campaign.swift` | Item catalogue, typed commands, authoritative minute clock, production, orders, economy, payroll, fixtures, and abstract risk |
| Persistence | `Sources/RelayCore/SaveStore.swift` | Versioned envelope, checksum, range and cross-reference validation, atomic replacement, and last-known-good recovery |
| App state | `App/PlaySession.swift` | Command dispatch, navigation, input state, contextual world actions, speech, and save triggers |
| Rendering | `App/HarborWorld.swift` | SceneKit resources, model reuse, frame-based input, level boundaries, visible fixtures, and vehicle projection |
| UI and audio | `App/RelayApp.swift`, `App/HarborSound.swift` | Landscape HUD, phone, property grid, synthesized dialogue, ambience, and effects |

Commands validate before state mutation. Timed jobs, wages, and deadlines run from the simulation clock and do not elapse while the app is suspended. The simulation applies clock changes minute by minute so sleeping and normal play share the same processing rules. File version, payload checksum, and validation are checked before a save is restored. Save files are private to the app container.

The meshes in App/Models come from the original Blender script in Art/build_models.py. Other scene pieces are generated in SceneKit. The icon and synthesized WAV assets were created for the earlier original branch. System speech uses iOS voices. There are no copied Steam game files in this branch.
