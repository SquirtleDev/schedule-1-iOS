# Schedule I Mono intake and native-port checkpoint

The new Drive ID is 1YqtJTMzScDC-lDoIZw-ZBUapVjQaTHOR. OAuth refresh and the complete verified download succeeded after the credentials were updated. The [verified archive checkpoint](VERIFIED_MONO.md) records the results. Keep downloads, inventories, recovered data and game-derived build outputs outside Git.

The [Unity export checkpoint](UNITY_EXPORT.md) covers the fixture build, original menu export, shader sources and Mono diagnosis. The [native path checkpoint](NATIVE_PATHS.md) records reflection-only loading, the minimal AOT reproducer and the stock Apple import audit.

For the activated Mac workflow, see [the private Mac runbook](PRIVATE_MAC.md). Resume the hosted work at [the hosted continuation checkpoint](HOSTED_CONTINUATION.md).

## Private intake

From the repository root, download the entire new ZIP using the three Cloud OAuth bindings. The downloader keeps the access token in memory and verifies the Drive byte count and MD5 before publishing a private file. Create the private parent directory with access limited to the current user. The extraction destination must not already exist.

```sh
python3 Tools/MonoAudit/download_drive.py 1YqtJTMzScDC-lDoIZw-ZBUapVjQaTHOR /private/stage/mono.zip
python3 Tools/MonoAudit/stage_zip.py /private/stage/mono.zip /private/stage/extracted > /private/stage/zip-inventory.json
dotnet build Tools/MonoAudit -c Release --artifacts-path /private/stage/tool-build
dotnet /private/stage/tool-build/bin/MonoAudit/release/MonoAudit.dll "/private/stage/extracted/Schedule I" > /private/stage/assembly-inventory.json
```

Use the directory containing Schedule I.exe as the scanner input. The ZIP utility streams each member to EOF, checking ZIP CRC, extracts into a temporary private directory, then publishes it after success. It reports archive and member SHA-256. The scanner uses PEReader without loading or executing the game. It reads native machine types, managed references, type and method counts, IL body lengths, internal calls and P/Invokes. A method body count alone does not validate semantic correctness, AOT viability or resolution. Next inspect Unity headers, scene references, scripting manifests, reflection and platform-dependent call sites in the real archive.

## Reference implementation triage

| Source revision | Source evidence and relevance |
|---|---|
| [Hollow Builder](https://github.com/huzaifahshahid71-ops/hollow-games-ios-builder/tree/efad041) | MIT. builder/inputs.py fingerprints a complete Mac player, builder/aot.py runs compatible Mono AOT, and convert_app.py rewrites existing ARM64 Mach-O and links iPhoneOS shims. phone/Sources/MachOConverter.m and IPAWriter.m implement the on-device equivalents for conversion and packaging. The profile shims cover AppKit input, CoreAudio, display and Metal device enumeration. File verification and staging patterns transfer. These Mono/Unity shims assume the tested Apple engine and require matching imports, ABI and runtime. |
| [recomp-kit](https://github.com/veritr1x/recomp-kit/tree/4a7da07) | MIT with scope in NOTICE. CMake translation pipeline for PE x86-32, host/gpu/metal includes a native D3D9 backend and iPhoneOS build tooling. The advertised mobile device playback status remains unverified upstream. Useful packaging and graphics design reference. |
| [recomp-toolkit](https://github.com/wraitii/recomp-toolkit/tree/05392ef) | MIT. Related code lineage to recomp-kit. cmake/Translate.cmake, the dx sources, and graphics/d3d8-wgpu bridge illustrate static x86-32 translation and host backend design. Its target list includes iOS. No evidence here of Windows AMD64 Unity player support. |
| [x86recomp](https://github.com/aplaino/x86recomp/tree/c8f7456) | MIT. tools/lifter/program.h and src/runtime/pe_image.cpp support PE32 and PE32+ AMD64. The ahead-of-time C++ lifter plus runtime model spans guest ABI, PE mapping, SEH/unwinding and game-specific Windows APIs. The relevant candidate for experiments on an isolated licensed AMD64 plugin. No proven Schedule I or iPhone Unity runtime. |
| [apple-silicon-port-factory](https://github.com/mweinbach/apple-silicon-port-factory/tree/dec5356) | Mixed MIT/Apache and LGPL notices. crates/x86-runtime retains an instruction interpreter and crates/port-loader maps and adapts the guest. crates/d3d12-metal is a graphics reference. Runtime guest execution is outside the selected architecture. |
| [NFSU2Recomp-iOS](https://github.com/lyszq/NFSU2Recomp-iOS/tree/e38069b) | MIT. tools/lift.py generates C for x86-32 and runtime/metal.m provides game-specific Apple graphics code. Useful evidence of the specialized architecture, with no AMD64 Unity coverage. |
| [ff7-recomp-ios](https://github.com/eepykith/ff7-recomp-ios/tree/2cf7b1f) | GPL-3.0 text. The x86-32 FF7 PC executable is the input. tools/build_ios_core.sh and src/ios/FF7MetalView.mm show ARM64 core integration and an iOS Metal view. FF7-specific and unavailable as a Unity runtime. |
| [source-recomp](https://github.com/kanapitsas/source-recomp/tree/06a3883) | GPL-3.0 text. tools/lift.py, PE relocation fixtures, tools/build_ios.py and runtime/ios/metal_ios.m implement pieces of a Source/Portal 2 port, including i386 fixtures and a native Metal host. The test workflow excludes proprietary game recompilation. |

Additional tools to evaluate against the verified archive include [UnityPy](https://github.com/K0lb3/UnityPy), [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET), [AssetRipper](https://github.com/AssetRipper/AssetRipper), [Mono.Cecil](https://github.com/jbevain/cecil) and [ILSpy](https://github.com/icsharpcode/ILSpy). Inspect each component's applicable license before incorporating its code. No upstream source was vendored.

## Architecture decision

Prefer original managed IL with an authorized Unity iOS player/export, and keep original scene and asset identities. First prove that a small set of actual script types attach to their original serialized components in a matching authorized Unity iOS export. Determine shader source availability and compile against Metal before deciding whether serialized Windows player data can carry over. AOT needs concrete generic instantiations, reflection preservation, internal-call bindings and supported iOS native plugins.

Hollow's approach is a viable alternative to evaluate if an authorized matching native Apple player becomes available. Unity version alone is insufficient. Compare runtime bindings, player data, assemblies, platform frameworks, native plugins and shader variants. Windows Mono AOT can address managed code generation but cannot replace UnityPlayer.dll. Static native lifting may help an isolated plugin if licensing permits. Lifting the whole Windows engine would still require Win64 ABI, exceptions, TLS, dynamic linking, threads and a complete graphics and platform implementation. LiveContainer is downstream of a linked iOS ARM64 app.

Implement engine-specific checks as profile stages feeding a common inventory, dependency audit, native build and packaging workflow. Leave the existing IPA workflows alone until an original-game build can be tested without uploading game content. No Apple binary, Metal scene, original gameplay, touch input or device launch was built or verified in this checkpoint.

## Verified here

The ZIP extractor passed a byte/hash round-trip and rejected traversal, duplicate case-insensitive paths, and file/directory conflicts. The .NET 8 inspector compiled with zero warnings and errors. A mixed engineering fixture detected managed method bodies, assembly references and AMD64 PE binaries. The inspector rejected the earlier IL2CPP directory as a Mono input. Hollow's four public source checks and public artifact audit passed in the prior review of the same revision. Four source-recomp relocation tests passed, the generated DLL fixture was blocked by missing clang, and the proprietary-plugin case skipped. No successful upstream physical-device tests were independently reproduced here.
