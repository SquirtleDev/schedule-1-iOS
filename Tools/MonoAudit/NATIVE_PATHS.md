# Native path checkpoint after b48d12d

## Path A — private Unity Editor reconstruction

The recovered menu and verified original DLLs remain in private staging. The local Editor log shows zero matching licensing entitlements and no valid Editor license. The Cloud shell has none of the configured GitHub Unity credential variables, no local Unity license file, and no floating-license binding. GitHub Actions secrets are available only to the authorized workflow, which passed the isolated Unity iOS fixture. That success does not license the separate Cloud machine. No CI license was exported or reused on the Cloud machine.

Using the same Unity version's official Linux Mono, ResolveOnly.cs reflection-loaded all 3,754 main assembly types and 554 firstpass types. These counts omit the metadata module pseudo-type. An exact assembly identity resolver tested original dependencies first, then tested the release ARM64 iPhoneOS reference directory before the original directory. Both passed type enumeration. In the second test, one iOS module and nine original assemblies were selected for the resolver's inheritance/type requests. This test leaves Editor attachment, method signatures, Unity internal calls and runtime behavior open. It invokes no game methods.

The recovered project has 68 DLLs under Plugins. The main code requests Unity.InputSystem 1.14.1.0, and Unity's package endpoint for Input System 1.14.1 is reachable. Unity's public 2022.3 URP source branch declares URP, Core and Shader Graph 14.0.12 and Unity 2022.3. This is a versioned candidate to check, since the source project's original package lock is absent. The original Windows Forms assembly has no counterpart in the installed iPhoneOS reference directory. Restoring package sources and selecting native targets must preserve the original plugin script GUIDs/file IDs and avoid adding duplicate runtime assemblies. The archived player has no loose Shader Graph, ShaderLab or HLSL source files. Recovering the 54 custom graphs still requires original graphs, includes and assets or an authorized matching Apple render build.

A private Editor import now requires an activated Unity 2022.3.62f2 machine, or a legitimate Unity Build Server/floating entitlement supplied for that environment. To reach a working menu through the official pipeline, use the matching package lock, Shader Graph/third-party source, and publisher-approved iOS native dependencies and ownership integration. An authorized private Apple build runner may also be used if it is permitted to process these game files.

## Path B — stock Apple runtime profile

The independent workflow downloaded the Unity installer directly, verified the checksum, and extracted only three unmodified ARM64 macOS binaries. An ARM64 host on macOS loaded stock Mono via dlopen and checked its embedding API and runtime build string. A separate local Linux embedding check initialized a Mono domain and loaded the independent managed control DLL. Neither test initialized Unity or loaded the game into a native Apple domain.

Hollow Builder's pinned SDK-gap diagnostic ran against the macOS runner's installed iPhoneOS SDK. It identified 109 engine imports absent from the SDK export index, including 25 each in CoreGraphics and AppKit and 15 each in OpenGL and CoreVideo. The Mono library showed zero missing symbols in this diagnostic. The launcher supplier dependency is its bundled UnityPlayer.dylib. A zero SDK count does not establish ABI compatibility, supported API usage or device loadability. The audit profile records the measured baseline. Hollow's existing UIKit-backed AppKit and CoreGraphics overrides provide starting points. Its Metal device shim cannot implement desktop CGL. A Metal-only startup path and the Unity display lifecycle must be verified, including whether the CGL imports are reached. Generated zero-return stubs provide no evidence of matching behavior.

The AOT assertion was reproduced without any proprietary game code. The two IL controls are in Diagnostics. ManagedControl compiled 1/1 method in full AOT. NativeIndirect, which uses a single unmanaged cdecl calli, exited 134 at the same managed-to-native wrapper encoder assertion (aot-compiler.c:3726). This isolates an upstream compiler behavior and leaves the best supported iOS handling to test. It gives no justification for ignoring the assertion or shortcutting the game's call.

## Reproduce the local control

Run these commands in a private scratch directory containing the two IL files, with UNITY_EDITOR_DATA pointing to the activated or installed Unity editor's Data directory.

```bash
core="$UNITY_EDITOR_DATA/MonoBleedingEdge"
mono="$core/bin-linux64/mono"
ulimit -c 0
"$mono" "$core/lib/mono/4.5/ilasm.exe" /dll ManagedControl.il
"$mono" "$core/lib/mono/4.5/ilasm.exe" /dll NativeIndirect.il
"$mono" --aot=full,asmonly,static,outfile=ManagedControl.s ManagedControl.dll
"$mono" --aot=full,asmonly,static,outfile=NativeIndirect.s NativeIndirect.dll
```

The reflection-only probe can be built with the same Unity Mono's mcs.exe. Pass the private original Managed directory and, optionally, the exact Releasearm64_managed directory as the second argument.

## Comparison

Path A avoids the macOS shim gap and the Mac Mono AOT compiler behavior by using the supported Unity iOS IL2CPP pipeline. It remains the strongest route to the original menu. Path B supplies a measured stock macOS compatibility baseline and the concrete work needed before attempting any iPhone runtime conversion. Both paths still need original or authorized portable Metal-ready data and a publisher-approved ownership path. No original menu frame, device session or iOS game binary was verified.

- [Unity stock Apple runtime audit](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48647726595)
- [Unity iOS fixture CI](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48645208272)
- [Unity 2022.3 URP package manifest](https://github.com/Unity-Technologies/Graphics/blob/2022.3/staging/Packages/com.unity.render-pipelines.universal/package.json)
