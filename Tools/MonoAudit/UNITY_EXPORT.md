# Unity Editor export and original-scene reconstruction checkpoint

This work starts from the verified Mono intake at 93c61f9. The private archive has not been replaced or uploaded to Actions. The earlier Dispatch Yard run 48599237363 succeeded through Unity export and macOS ARM64 linking. That existing project is only prior toolchain evidence.

## Isolated precompiled component test

The new workflow, mono-audit-ios-fixture.yml, uses its own small scene solely to test an imported compiled MonoBehaviour. It creates the managed DLL from independently authored fixture code against the exact CoreModule from the pinned Unity 2022.3.62f2 image. Unity assigns a non-default serialized field, saves and reloads the scene, calls its method, and verifies that the MonoScript resolves to the plugin DLL. It then exports an IL2CPP iOS Xcode project with Metal and ARM64 configured. The macOS job builds the unsigned project for iPhoneOS. The checkout is read-only, Unity credentials are scoped to the Unity action, and the exported Xcode artifact contains the fixture alone.

Local standalone builds of the managed fixture DLL and Editor script passed with zero warnings and errors. GitHub run 48645208272 passed the serialized reference check and the Editor Xcode export. The macOS job passed on Xcode 16.4 with the iPhoneOS 18.5 SDK. It verified the executable's ARM64 architecture and Mach-O iPhoneOS platform with minimum iOS 16.0. Neither test establishes rendering, installation, or on-device behavior of the original game.

## Private original menu export

AssetRipper exported level0 and its staged global/sharedassets0 inputs using DllExportWithoutRenaming and YAML shader mode. The export and post-export completion markers were present. The supervising process hit a low-space threshold and returned 143 as export was finishing. Full project and cross-scene completeness are unverified. The resulting ~1.9 GiB project is in RAM-backed private staging, with its location recorded in /tmp/schedule-mono-private/level0-export-location.txt. If that area resets, rerun only /tmp/schedule-mono-private/export_level0.py against the existing reduced input, changing its output directory to private storage with room for the export.

- Menu.unity contains 2,449 script references with local GUIDs. Recomputing Unity's DLL local-file IDs from original type names with the same hash algorithm used by AssetRipper resolved all 2,449 uniquely across eight original assemblies. Of these, 1,003 match Assembly-CSharp.
- Every one of the eight referenced DLLs differed byte-for-byte from its staged original. AssetRipper's no-rename mode does not guarantee binary identity. The private test project now has the verified original Assembly-CSharp and Assembly-CSharp-firstpass bytes with unchanged importer metadata. The AssetRipper versions are retained under AuxiliaryFiles. Other DLLs require deliberate matching and dependency checks before use.
- The stock Linux Unity 2022.3.62f2 Editor was given the recovered project and iOS target in batch mode. It stopped before import at “No valid Unity Editor license found.” GitHub license secrets were not transferred to this private environment, and game content was not sent to the GitHub-hosted runner.
- A static comparison matched all 282 directly referenced UnityEngine type names from the main DLL and 141 from firstpass where the corresponding module was in the shipped iPhoneOS managed variations. UnityEngine.UI, distributed with the project UI package, was outside that module directory. This tests type names only, with method signatures, internal calls, package versions, linker stripping and AOT all yet to verify.

## Mono AOT failure

Address symbolization tied the assertion to encode_method_ref, via encode_patch and emit_got_info. A debugger breakpoint immediately before the abort on Unity's unchanged Linux Mono 6.13.0 captured wrapper subtype 17 and a wrapper_native_indirect_* method. In Unity's source revision 98b53367, subtype 17 is WRAPPER_SUBTYPE_NATIVE_FUNC_INDIRECT. The managed-to-native AOT encoder accepts icall, native-function AOT, ordinary and P/Invoke wrappers in this path, but asserts on the indirect subtype. This identifies the compiler failure category, not the original gameplay call site. No assertion, game code, or runtime was patched. Hollow Builder's game-specific compiler adaptations and Mac Mono host cannot be assumed to solve this wrapper or provide a matching Apple Unity engine.

## Graphics and native platform integration

- The 206 private shader identities were categorized. They include 54 under Shader Graphs. Ten names matched exact ShaderLab declarations in a sample of Unity's 2022.3 URP source, including Lit, Simple Lit, Unlit, Terrain Lit, particles, Blit and UberPost. These are candidate same-name sources for stock shaders. Package revision, material properties, keywords, passes and actual Metal output require validation. The exported YAML is useful for retaining identities and properties and still contains the Windows-dependent shader data.
- To reconstruct the original look, obtain the matching URP/Shader Graph package lock and authorized original shader graphs, HLSL includes, subgraphs, VFX assets and third-party source/license for the custom water, fog and volume shaders. A matching player with verified Metal shader data is another usable input. A Shader Graph display name cannot regenerate its node graph.
- Rebuild Burst jobs using the compatible Unity Burst package and iOS AOT where the authorized job input is available. Replace the Windows active-window and dialog boundaries with the Unity lifecycle and a native document picker through a publisher-approved port. These changes need actual call-site and state-equivalence tests.
- Steamworks.NET binds to the shipped Windows Steam library and Steam client. A standalone iOS build needs a publisher-supported ownership design, for example server-side Steam account association and ownership verification where authorized and supported, with no publisher secret in the app. Keep the Steam initialization and entitlement contract intact until an approved replacement exists.

## Official stock Mac Mono runtime

Unity's official release API lists a 2022.3.62f2 Mac Mono support module. The 551,827,460-byte package matched the installer MD5 from Unity. A data-only inspection of its package payload verified ARM64 Mach-O slices in the release launcher, UnityPlayer.dylib and libmonobdwgc-2.0.dylib. Their platform metadata targets macOS. The stock engine directly imports Carbon, AppKit, OpenGL, Metal, IOKit, AudioUnit and CoreAudio. This is a legitimate same-version runtime candidate for a stock macOS control build, but it supplies neither a Schedule I Apple player nor Metal-ready game data. Hollow Builder requires a new independently validated profile for this exact engine and its iOS shim surface. No retagging, signing or game execution was attempted.

## Next gate

Use a licensed private Unity 2022.3.62f2 build environment for the recovered menu, or a publisher-provided portable project/scene export with matching Packages, ProjectSettings, source shaders and platform ownership integration. Start by checking the original plugin references and scene import without starting gameplay. Then validate one original material under Metal and one original component under the iOS linker before expanding the scene. Keep the fixture workflow independent from all game files. No native Schedule I build, IPA, launch or device test has been verified.

## References

- [Unity fixture build and Xcode link](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48645208272)
- [Unity Mono AOT encoder](https://github.com/Unity-Technologies/mono/blob/98b53367/mono/mini/aot-compiler.c#L3717)
- [Unity Mono wrapper types](https://github.com/Unity-Technologies/mono/blob/98b53367/mono/metadata/marshal.h#L116)
- [Unity 2022.3.62f2 release and modules](https://services.api.unity.com/unity/editor/release/v1/releases?version=2022.3.62f2)
- [Unity 2022.3 URP source](https://github.com/Unity-Technologies/Graphics/tree/2022.3/staging/Packages/com.unity.render-pipelines.universal/Shaders)
