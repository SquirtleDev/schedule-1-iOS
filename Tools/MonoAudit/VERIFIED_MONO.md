# Verified Schedule I Mono archive checkpoint

## Intake and static verification

Google accepted the form-encoded OAuth refresh using the three configured HTTP secret bindings. A second refresh also succeeded. No credentials were persisted. The private download matched Drive's byte count and MD5. SHA-256 was fc95b4916156f89fc873637d361acac1650253921273f6a8a8211715a6e4d768. ZIP CRC validation and extraction completed for 291 files, totaling 6,733,661,341 bytes from a 2,354,796,957-byte ZIP.

On the Cloud machine, the verified archive, extraction, inventories and tool logs are under /tmp/schedule-mono-private. The extracted game root is extracted/Schedule I. Preserve these files privately. Nothing from that directory is needed in GitHub.

| Managed assembly | Bytes | Types | Methods | Nonempty IL bodies |
| --- | ---: | ---: | ---: | ---: |
| Assembly-CSharp.dll | 4,471,808 | 3,755 | 28,389 | 28,024 |
| Assembly-CSharp-firstpass.dll | 785,408 | 555 | 4,199 | 4,136 |

The PE scanner read 171 managed assemblies and seven native binaries with zero parse errors. All referenced assembly simple names are present. This does not check versions, member binding or AOT closure. The metadata references Unity URP, Input System 1.14.1, TextMesh Pro, Burst, FishNet, Steamworks.NET, Windows Forms and Ookii.Dialogs. The main game assembly imports GetActiveWindow, while Steamworks.NET imports steam_api64. The game EXE, UnityPlayer, Mono engine and helper, crash handler, Burst library and Steam library are AMD64 PE32+.

The original StreamingAssets, ScriptingAssemblies.json, RuntimeInitializeOnLoads.json, scenes, shared assets, .resS data and .resource files are present. Eight inspected Unity file headers have serialized version 22, editor version 2022.3.62f2 and target 19 (StandaloneWindows64).

## Original assets and scene references

AssetRipper loaded the actual game data and completed its scene, animator, audio mixer and lighting processing. UnityPy independently enumerated the original scenes and shared asset files. A deterministic sample of 100 MonoBehaviour script pointers per scene resolved all 300 pointers using the serialized object headers. The three samples had 49, 79 and 54 Assembly-CSharp references, respectively. This tests pointer identity and leaves field deserialization, complete dependency closure and runtime binding unverified.

Across globalgamemanagers.assets, resources.assets and sharedassets0–2, UnityPy read 206 Shader objects, all with D3D11 blobs and none with a Metal blob. This is a concrete blocker for using the packaged PC shaders unchanged. A native route needs authorized shader source/rebuildable equivalents and material validation in Metal. The inspection did not export or rebuild a Unity project.

## Tool experiments

- Unity 2022.3.62f2's Linux Mono compiled Assembly-CSharp-firstpass in full AOT, emitting host x86-64 assembly and reporting 9,168/9,168 compilation units including generated helpers. This differs from the managed method definition count.
- The same compiler aborted on the main assembly in full AOT at aot-compiler.c:3726 with the wrapper subtype assertion. Interpreter-support mode emitted a host module with 0/0 compiled methods and does not establish gameplay execution. No Apple-compatible Mono runtime or cross-AOT output was built.
- Standalone IL2CPP conversion on Linux stopped before code generation because the converter lacked a platform-bound UnityAot profile, including when passed an ad hoc iOS platform argument. The supplied Unity iOS module has IL2CPP player variations. Its dedicated converter executable is macOS Mach-O. The probe did not run a supported Unity Editor iOS export and is not evidence that the original managed IL is incompatible with IL2CPP.

## Next implementation gate

The grounded route is the official Unity Editor and Xcode pipeline with an authorized project or portable export inputs. Preserve the assemblies' identities, map the original scripts to scene references, and first verify one original scene section with a genuine original component and its original material. This requires compatible Apple player data, a Metal shader build, iOS handling for Burst and desktop APIs, and a publisher-supported ownership path for the Steam-dependent initialization. Alternatively, an authorized matching Apple player would provide a real target for Hollow Builder's ABI, Mono and native dependency checks. The Windows archive supplies neither of those native player inputs. No iOS binary, IPA, signatures, on-device graphics, controls or original gameplay execution were verified.
