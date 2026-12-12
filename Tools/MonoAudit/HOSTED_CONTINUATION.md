# Hosted original-menu continuation checkpoint

## Resume state

- Branch: `codex/schedule-i-mono-audit`.
- Latest passing hosted shader implementation: `b69f6356524817d808e2ac986d6916c1dae3a02d`. The most recent iOS export attempt was `1173ac7` and failed during assembly resolution. Hosted recovery/import was introduced at `b87f84605cb2d851c16908ad16e387d5d6502e17`.
- Workflow: `.github/workflows/mono-audit-hosted-menu.yml`. Key source lives under `Tools/MonoAudit/PrivateRunner`.
- Drive file ID: `1YqtJTMzScDC-lDoIZw-ZBUapVjQaTHOR`. The verified archive is 2,354,796,957 bytes, SHA-256 `fc95b4916156f89fc873637d361acac1650253921273f6a8a8211715a6e4d768`.
- The verified private Cloud staging may survive under `/tmp/schedule-mono-private`. GitHub job staging was deleted on both completed hosted attempts. Neither run uploaded any artifact. Never copy the original archive, recovered project, assemblies, raw Editor logs, or output binaries into Git.

| Run | Result |
| --- | --- |
| [48649487704, attempt 2](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48649487704/attempts/2), job `149530532092` | Repository Google OAuth secrets refreshed successfully and could read private archive metadata. Same-host Unity 2022.3.62f2 activation and iOS Build Support passed. |
| [48652491904](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48652491904), job `149531343622` | Full archive download and SHA-256 check passed. Reconstructed and opened the original menu, with 25 roots, zero missing scripts, zero C# compiler errors, and no package resolution error. Stopped before Xcode export. |
| [48655621290](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48655621290), job `149542494888` | Reproduced the passing original menu import. Unity entered the iOS BuildPipeline, returned Failed and emitted no Xcode project. The reported failure category was assembly resolution. |

## Exact build result retained by the private job

The second run changed only iOS build settings and diagnostics relative to the successful import. It set an isolated Bundle ID and numeric version `0.4.7`, build number `1`, iOS 16.0, IL2CPP, Metal, and ARM64. The actual filtered Unity result was:

```json
{
  "buildCategories": ["assemblyResolution"],
  "buildReport": {"errors": 52, "result": "Failed", "warnings": 17383},
  "compilerErrorCount": 0,
  "errorCodeFamilies": [],
  "errorLineCount": 175,
  "knownNamesInBuildErrors": ["System.Windows.Forms", "Assembly-CSharp", "UnityEditor", "netstandard"],
  "unity": {
    "compilerErrorCodes": [],
    "licensingError": false,
    "packageResolutionError": false,
    "sceneResult": {"missingScripts": 0, "roots": 25},
    "xcodeExported": false
  },
  "verifiedUnsignedIPhoneOSBinary": false,
  "xcodeExportStarted": true
}
```

The report confirms assembly-resolution failures. It shows which allowlisted names occurred somewhere in build-error lines, and does not establish that each name was the unresolved assembly or show which assembly requested it. The raw error strings were private and were deleted with the runner staging. No C# compiler or package-resolution error occurred. Xcode did not start.

## Remaining dependency work

1. Add an allowlisted **requester → unresolved assembly** diagnostic to `report_hosted.py`. Parse only assembly simple names from recognized resolver messages, report scoped known names or a hash/count, and never print raw lines, file paths, or game symbols. Normalize multi-line Unity error blocks before matching. Add synthetic tests for the parser, then rerun the hosted job with this diagnostic rather than repeating activation research.
2. On confirmed resolver output, distinguish framework/profile references (including netstandard), runtime code that references editor libraries, and Windows-only code. The original main assembly and Ookii.Dialogs directly reference System.Windows.Forms. A private IL scan mapped all direct Windows Forms and Ookii calls to three Windows standalone file-browser methods. Obtain authorized source or an iOS-ready assembly for the corresponding platform boundary. Preserve original game script identities and use a real iOS document picker. Never replace a missing assembly with a fake success stub.
3. Preserve the Steam ownership path. The shipped Windows Steam library is PE/AMD64 and the gameplay assembly contains 64 direct Steamworks callers. Native iOS needs publisher-approved integration and a legitimate ownership path. Burst also needs compatible source/package input or publisher-built ARM64 iOS output.
4. For Metal, the recovered menu has 107 directly referenced materials. 105 use 12 recovered compiled shader assets, and two use Unity built-ins. Four exact shader names match candidate stock URP source declarations and account for 84 materials. Six of the 12 are Shader Graph names. The menu export contains 115 shader asset objects but zero rebuildable loose ShaderLab files. Across the Windows archive, all 206 inspected shader objects contain D3D11 variants and none contain Metal. Obtain the original URP/Shader Graph package lock, graph sources, includes, and rights-cleared third-party source for unmatched shaders. Verify one original material's keywords, passes and rendering with Metal before expanding.
5. Use the existing Editor scene check as the acceptance baseline (25 roots, zero missing scripts). After Unity emits the Xcode project, link unsigned ARM64 on the same Mac, verify its iPhoneOS Mach-O platform and report the result only. The hosted workflow deletes all original and derived game data, even on success. A durable deliverable requires a separately authorized private destination. Device installation, signing and rendering have not been tested.

## Resume commands

```sh
git fetch origin
git switch codex/schedule-i-mono-audit
git pull --ff-only origin codex/schedule-i-mono-audit
gh run list --workflow mono-audit-hosted-menu.yml --branch codex/schedule-i-mono-audit
gh run view 48655621290 --json conclusion,jobs,url
```

A push to the trusted branch that changes `.github/workflows/mono-audit-hosted-menu.yml` or a file under `Tools/MonoAudit/PrivateRunner/` starts the private hosted job. Use the sanitized workflow summary. Rerunning the unchanged job only reproduces the same diagnostic coverage.

Google OAuth names already configured in repository Actions secrets are GOOGLE_CLIENT_ID, GOOGLE_CLIENT_SECRET and GOOGLE_REFRESH_TOKEN. Existing Unity Actions authentication is working after the official Unity CLI installs the exact Editor and iOS module. There is no separately required GitHub environment. The job's branch guard and repository visibility guard must remain in place. Leave Unity activation on the runner where it is used. Do not copy a machine-bound license or print credentials.

Local activated-Mac commands are in [PRIVATE_MAC.md](PRIVATE_MAC.md). Prior exact Unity, asset, Mono AOT and platform checks are in [VERIFIED_MONO.md](VERIFIED_MONO.md), [UNITY_EXPORT.md](UNITY_EXPORT.md) and [NATIVE_PATHS.md](NATIVE_PATHS.md). Continue with the linker diagnostics and focused fixes rather than repeating those checks.

## Follow-up maintained on this branch

- [48679240894](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48679240894), job `149625371353`, commit `685d301`, reproduced the menu import and the exact 52 errors / 17,383 warnings. The first, quote-only requester parser returned no pairs. It was expanded to accept unquoted names and produce a bounded allowlisted context, with a passing synthetic test.
- [48681793187](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48681793187), job `149634290554`, commit `1173ac7`, tests Unity's supported iOS .NET Standard profile and compiles candidate shader passes using Unity's iPhoneOS Metal shader compiler. It uses the same verified archive, licensed private menu reconstruction and no-artifact workflow. The GameCI/Xcode command is unchanged outside the targeted API profile and shader test.
- The recovered binary metadata shows two direct references to System.Windows.Forms 2.0.0.0, from Assembly-CSharp and Ookii.Dialogs. The 68 recovered runtime plugin DLLs have no direct UnityEditor reference. The original menu has ten serialized instances each of the save-import and save-export controls, which call synchronous Windows file selection. Preserve those operations through an authorized asynchronous iOS document picker and menu continuations. Neither pruning those controls nor adding a dummy WinForms assembly is a valid gameplay port. The Steam API call sites include RestartAppIfNecessary, Init and auth-ticket APIs. Startup still requires an authorized real ownership integration.

### Menu shaders

The six confirmed stock candidates now cover 94 of the 105 affected original menu materials. Four URP shaders come from Unity Graphics revision `03ca85dffdde4b7bc1d6870074e6f5ff9f0352a3`. Two TextMesh Pro shaders come from the exact Editor's bundled TMP 3.0.7 Essential Resources. All six pass exact declared shader-name and property-name/type comparisons. The private overlay preserves the original shader GUID and Unity Shader file ID 4800000, keeps original menu material values and keywords byte-for-byte, and archives the replaced Windows shader assets in private runner staging. It stages official HLSL includes without importing duplicate managed Unity packages. Local tests validated the exact replacements and include graph, including the Metal platform header. This is not evidence of pass, variant, or visual equivalence.

For the other six Shader Graph assets, found 599 DXBC containers with SHDR or SHEX program chunks and no DXIL chunks. Twelve representative original vertex/fragment stages (one of each per graph) translated and linked back to their exact Unity pass, keyword and per-variant parameter-blob metadata. vkd3d and SPIRV-Cross emitted 12 SPIR-V stages, 12 HLSL stages and 12 iOS MSL stages. DXC compiled the HLSL into 12 DXIL containers. This does not create six importable ShaderLab assets. The sample DXBC containers lack RDEF reflection chunks. The register-preserving vkd3d path keeps D3D register classes separate, but the sampled Unity common parameter tables alone covered complete constant-buffer slots for only 2 of 12 stages and complete texture slots for only 1 of 6 textured stages. The custom Shader Graph validation below adds per-variant decoding and independent register coverage checks. Platform validation remains open. Prioritize authorized graph/ShaderLab sources or continue from those exact bindings, render states and variants. The next code should not guess uniform names, bake surrogate textures or substitute unrelated shaders.

### Reproduce the private shader samples

On the original private Cloud workspace, use a new private output directory. These commands require the existing UnityPy environment and the private inventories already generated. Keep all derived source, bytecode and binding data outside Git.

```sh
stage=/tmp/schedule-mono-private
tools="$stage/shader-compiler-tools/root/usr"
LD_LIBRARY_PATH="$tools/lib/x86_64-linux-gnu" /tmp/hollow-review-venv/bin/python -B \
  Tools/MonoAudit/Diagnostics/translate_graph_samples.py \
  "$stage/extracted/Schedule I/Schedule I_Data" "$stage/shader-identities.json" \
  "$stage/menu-shader-identity-audit.json" "$stage/next-private-graph-samples" \
  --compiler "$tools/bin/vkd3d-compiler" --cross "$tools/bin/spirv-cross" \
  --audit-all-parameter-blobs

cc -Wall -Wextra -Werror -I"$tools/include/vkd3d" \
  Tools/MonoAudit/Diagnostics/map_dxbc_registers.c -L"$tools/lib/x86_64-linux-gnu" \
  -lvkd3d-shader -o "$stage/shader-compiler-tools/map-dxbc-registers"

registers="$stage/next-private-graph-registers"
mkdir -m 700 "$registers"
for sample in "$stage"/next-private-graph-samples/*.dxbc; do
  name=$(basename "$sample" .dxbc)
  LD_LIBRARY_PATH="$tools/lib/x86_64-linux-gnu" \
    "$stage/shader-compiler-tools/map-dxbc-registers" "$sample" "$registers/$name.spv"
done
python -B Tools/MonoAudit/Diagnostics/check_graph_shader_registers.py \
  "$stage/next-private-graph-samples" "$registers" --cross "$tools/bin/spirv-cross"
```

The local translators were Debian vkd3d 1.2-15+b2, SPIRV-Cross 2021.01.15+1.4.304.1-2, and Microsoft DXC v1.8.2505.1. To reproduce DXIL, feed the compiler's register-preserving SPIR-V output through SPIRV-Cross with `--hlsl --shader-model 50`, then run DXC `-E main -T vs_6_0` for vertex stages and `-E main -T ps_6_0` for fragment stages. DXIL validity only establishes a compile path, not Unity material or device parity.

### Latest confirmed iOS blocker

Run 48681793187 opened the original menu with 25 roots and zero missing scripts, then reported `Failed to resolve assembly` for `System.Windows.Forms` in the iOS build. That run recorded 181 BuildReport errors and no C# compiler errors, warnings, Xcode export or Mach-O link. The sanitized resolver did not identify a requester in that specific message. Independent metadata confirms direct Windows Forms references from the original Assembly-CSharp and Ookii.Dialogs binaries. The .NET Standard profile experiment did not resolve this dependency. The private export script now leaves the target API profile at the reconstructed default.

Save import and export are real original menu controls. Their synchronous click handlers select paths and then call the original save archive routines. Retain those archive operations and adapt the call sites to asynchronous iOS file selection and export completion. [UnityNativeFilePicker](https://github.com/yasirkula/UnityNativeFilePicker/tree/f2347e789ccfe35655d2955ca7b4b21123143efd) is an inspected MIT candidate with real UIDocumentPicker import and export callbacks. It does not resolve the synchronous call sites by itself. The Windows Steam startup and ticket APIs remain untouched. The original menu contains components that call the lazy Steam initialization path, including save-system and lobby components. An authorized Apple platform integration remains necessary for a booting port.

The first stock shader probe incorrectly selected zero materials via the Editor's dependency enumeration. The replacement test uses a private manifest listing the exact 94 original material paths and keyword sets, expected six imported shader identities, resolved bindings and per-stage compiler results. [48684465994](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48684465994), job `149643484219`, commit `d02924f`, runs this targeted test and stages only the necessary original menu members from the already hash-verified archive. It does not retry the known Windows Forms linker failure.

### Verified original menu material bindings

Run [48684465994](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48684465994) compiled 48 iOS Metal stages with zero stage failures but resolved 0 of 94 material references. The recovered material pointers had type 2 (serialized native asset). Their rebuilt ShaderLab targets are imported assets. Commit `b69f635` changes just the pointer type to 3 for the six matched shader GUIDs and file ID 4800000, retaining GUIDs, object IDs, keywords and values.

Run [48686790334](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48686790334), job `149651544680`, passed on the licensed hosted Mac. Unity opened the original menu with 25 roots and zero missing scripts. It verified all six shader identities, loaded all 94 materials, bound 94 of 94 to the expected shaders and compiled 48 of 48 requested iOS Metal stages. There were zero C# compiler errors and zero uploaded artifacts. This focused run did not start Xcode export or test runtime rendering. The six custom graph shaders for the other 11 affected materials remain open.

The focused run still records the allowlisted `Failed to resolve assembly` occurrence for `System.Windows.Forms` without a requester in the resolver message. Continue from the two verified direct references and original save import/export call sites. A full boot also needs an authorized iOS implementation of the game's Steam startup and ownership boundary. Xcode linking, signing and device testing are still pending.

```sh
gh run view 48686790334 --json conclusion,jobs,url
gh run view 48681793187 --json conclusion,jobs,url
```

### Custom Shader Graph binding validation

The version 202012090 parameter reader now consumes all 336 distinct vertex and fragment parameter blobs referenced by the six original menu graphs, including 120 with struct records. It keeps unverified numeric fields raw. Compared the shared and decoded per-variant bindings against register-preserving SPIR-V reflection for the 12 sampled stages. All 27 matched Unity variants cover every reflected constant-buffer, texture and sampler register. The reader rejected 1,344 deliberately malformed copies. Rebuilding the sampled SPIR-V with the register mapper produced byte-identical binaries to the previous register-preserving samples.

These checks verify the observed record boundaries and register coverage. They do not validate constant-buffer member semantics, sampler state, pass render state, complete program coverage or the appearance of a Unity material. The next shader step is a private Unity import and rendered comparison of one complete original custom pass, with the original graph sources or an authorized build that supplies the graphics inputs where available. No original shader blobs, decoded metadata, translated source or compiled samples are in Git.

### Save picker adaptation and subsequent export

Commit `5a2e00a` adapts the hash-pinned Windows gameplay DLL in a fresh private recovery. The updated import button passes the selected ZIP to its original extraction and menu continuation. Export invokes the original ZIP method and presents that archive through Apple's document picker. Unity script identities, serialized fields and original ZIP methods are preserved. The desktop SFB panel methods are unsupported in this iOS build, including the separate development log exporter. Steam initialization, authentication and ownership code remain intact.

Compiled the bridge and rewriter on Unity 2022.3.62f2's Linux toolchain. Compared 28,347 methods outside the modified file-dialog surface against the original and verified the new gameplay DLL has no Windows Forms, Ookii or user32 reference. Ran the original ZIP exporter from the adapted assembly and verified the archive's original root convention and fixture bytes. This test did not invoke UIKit or simulate importing a save in the original running menu.

[Hosted export 48804755460](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48804755460), job `150051989204`, applied the picker patch, compiled its Objective-C++ source for ARM64 using Apple's iPhoneOS SDK, and reimported the original menu with 25 roots and zero missing scripts. The prior Windows Forms assembly error was absent, as were all assembly-resolution markers. Unity still returned Failed with 178 errors and 1,005 warnings before writing an Xcode project. The old sanitizer did not classify any of those errors. The new build capture records Unity Error, Exception and Assert messages from both the log callback and BuildReport in private staging and prints only redacted normalized diagnostic shapes in CI. The workflow deletes staging and publishes no game artifacts.

[Diagnostic export 48809622762](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48809622762), job `150069201482`, reproduced the native picker and menu verification and again reached Unity's player script build without a Windows Forms or other resolver error. The six unique captured diagnostics included two serialized-file load messages, two generic build errors, a null-reference exception, and “building player scripts failed.” Unity reported 178 errors and 1,005 warnings and emitted no Xcode project. The first capture redacted the failing paths and discarded the stack. The next capture retains only known Unity engine filenames, private asset file categories and the allowlisted Unity build stack frames. Do not infer which serialized file failed from the first report.

The next hosted revision is `b97b51990ed379c1016829cb5234930a39665663`. Locally the same staging script regenerated the serialized Metal particle asset. AssetRipper recovered the original menu from it and the manifest identified both original menu materials with the retained shader GUID and file ID. The Unity Editor pass-count and runtime material checks are pending.

[Hosted export 48813817703](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48813817703) and [Metal regression 48813817727](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48813817727) were both skipped before checkout or any job steps. GitHub reports the repository visibility as public. The existing private-repository guard is required for workflows that stage the original game. Restore private repository visibility, then trigger a fresh push with a changed path covered by the hosted workflow. Re-running the skipped push may retain the old event visibility. The default branch does not carry this workflow. Keep all archive, native application, and shader output in private staging.

Separately, the stock Unity 2022.3.62f2 IL2CPP converter accepted the bridge targeting iOS ARM64, using the iOS player module references and the Unity AOT Apple framework profile in a 23-assembly closure. It generated the direct C call to `ScheduleDocumentPicker` and the reverse P/Invoke trampoline for the static document-picker callback. This isolated conversion does not establish full-game IL2CPP conversion or a linked application.

### Complete custom menu program translation audit

The six remaining menu shaders contain 599 vertex and fragment program occurrences, representing 351 unique DXBC programs (55 vertex and 296 fragment). All 351 translated to SPIR-V with original D3D register indices, HLSL, and iOS-targeted MSL source. All 351 HLSL outputs compiled with DXC to validated DXIL containers. This expands the program translation coverage and does not add ShaderLab assets, bind the other 11 original materials in Unity, or establish Metal rendering parity. Use the original graph sources, generated shader source with original pass settings, or a fully verified binary-to-source import path to reach those tests. One issue in the binary-to-source route is that the stock Unity HLSLcc Metal backend fails on these stripped D3D11 samples without their original D3D reflection. The SPIR-V route carries register declarations but still needs Unity-named, typed buffer members, platform-appropriate pass state and verified vertex/fragment linkage.

The public Unity HLSLcc backend at revision `3ea1fcd6bd0ac445bc078de0bf32f0950188577b` exited with a fault on all 12 raw stripped samples. An isolated bridge rebuilt the SM4 reflection table for the original Particle Shader's default vertex/fragment pair from recovered shared metadata, preserving its instruction and signature chunks. Both stages emitted named Metal source and the two fragment varyings matched the paired vertex outputs. [Hosted run 48807465513](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48807465513), job `150061602105`, compiled both stages with Apple's iPhoneOS Metal compiler and linked each into an MTLB library. The runner deleted those libraries and published zero artifacts. This verifies Metal toolchain compatibility for the pair. The emitted buffer structs pack members according to Metal reflection, so reconcile their sizes and offsets before Unity material use. Unity import, pipeline creation, material binding and visual validation of this generated pair remain open. Keep the MIT and BSD notices when redistributing HLSLcc.

The official Unity iOS module provides an exact engine-format baseline in `PlaybackEngines/iOSSupport/Trampoline/Data/unity default resources`. The container auditor verified 58 source-backed Metal stage records across six stock shaders. Their program headers use version 202012090 and types 23 and 24. Each stage contains a version 6 Metal payload headed by `0xF00DCAFE`, the `xlatMtlMain` entry at byte 48, MSL beginning at byte 60, and a stage-specific trailer. The same versioned reader decoded all 28 Metal parameter records in those stock tables. This confirms a source-backed Metal asset route exists in the exact engine revision. Authoring the corresponding trailers and parameter tables for the recovered graphs, packed buffer offsets, and runtime material and lighting tests remain open. Do not substitute stock trailers or buffer records for the original graph's stage data.

[48810119479](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48810119479) recompiles the original pair with static assertions for four packed Metal constant buffers. [48811100758](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48811100758), job `150074375617`, extends this to the entire original Particle Shader. All 11 distinct stages across four original passes compiled and linked individually into iPhoneOS Metal libraries. The audit mapped 34 keyword variants and checked Metal varyings for all 16 fragment variants against their vertex candidates. All source stayed in ephemeral staging.

The probe now also writes private channel trailers and named packed parameter blobs for those 11 stages. The trailer encoder independently reproduces all 58 official stock trailers, including vertex semantic masks and the eight-byte fragment trailer. The parameter writer round-trips the material and engine buffer names, slots, sizes and member offsets through the versioned reader. Its regenerated MSL is byte-identical to the source compiled by the hosted run. The original shader still needs a proven Unity asset table with the correct program header, variant-selection data and material readback. The other five graphs need remaining reflection and layout work for their richer resource and struct records.

The private serialized-asset packer now re-encodes all 58 official Unity Metal program records byte-for-byte as a format control. It built a Metal-only copy of the original Particle Shader in private staging with 40 stage and parameter records and all 34 original variants. Reopening the asset verified every program and parameter index and preserved the original shader object ID, material properties, render states and keywords. Comparing the original and rewritten file showed exactly one changed shader object among 108,199 objects. AssetRipper exported that same shader as Unity YAML with file ID 4800000. Unity Editor import and original material rendering of this serialized replacement remain to be tested. The original archive and the two original materials were untouched.

```sh
/tmp/hollow-review-venv/bin/python -B Tools/MonoAudit/Diagnostics/stage_original_metal_asset.py \
  '/tmp/unity-2022.3.62f2/Editor/Data/PlaybackEngines/iOSSupport/Trampoline/Data/unity default resources' \
  "$stage/extracted/Schedule I/Schedule I_Data/sharedassets0.assets" \
  "$stage/private-graph-particle-with-player-metadata" "$stage/next-private-particle-metal-asset" \
  --shader 'Shader Graphs/Particle Shader'
```

```sh
stage=/tmp/schedule-mono-private
tools="$stage/shader-compiler-tools"
LD_LIBRARY_PATH="$tools/root/usr/lib/x86_64-linux-gnu" /tmp/hollow-review-venv/bin/python -B \
  Tools/MonoAudit/Diagnostics/audit_graph_programs.py \
  "$stage/extracted/Schedule I/Schedule I_Data" "$stage/shader-identities.json" \
  "$stage/menu-shader-identity-audit.json" "$stage/next-private-graph-all-programs" \
  --register-mapper "$tools/map-dxbc-registers" \
  --cross "$tools/root/usr/bin/spirv-cross" --dxc "$tools/dxc/bin/dxc"
```

To reproduce the HLSLcc pair, unpack the pinned HLSLcc source outside Git and point `hlslcc` at that directory.

```sh
diagnostics="$PWD/Tools/MonoAudit/Diagnostics"
(
  cd "$hlslcc"
  c++ -std=c++11 -O1 -I. -Iinclude -Isrc -Isrc/cbstring -Isrc/internal_includes \
    "$diagnostics/hlslcc_metal_probe.cpp" src/*.cpp src/cbstring/*.c -o menu-metal-probe
)
/tmp/hollow-review-venv/bin/python -B "$diagnostics/probe_graph_metal_reflection.py" \
  "$stage/extracted/Schedule I/Schedule I_Data" "$stage/shader-identities.json" \
  "$stage/menu-shader-identity-audit.json" "$stage/next-private-graph-reflection-proof" \
  --hlslcc "$hlslcc/menu-metal-probe" --shader 'Shader Graphs/Particle Shader'
```

### Publisher-supported iOS startup

The current Steamworks API startup relies on a supported Steam client, a matching App ID and a licensed account. Valve documents the Intel and ARM variants of its **macOS** library. That documented Mac binary is not an iPhoneOS library. Keep the original startup and ticket calls until there is an authorized platform integration. [Steamworks API setup](https://partner.steamgames.com/doc/sdk/api)

Valve documents a separate browser path using Steam OpenID for user identity and `ISteamUser/CheckAppOwnership` from a secure server for the game's license. This endpoint requires the game's publisher API key. An iOS client could use `ASWebAuthenticationSession` to open the publisher's login flow, verify a first-party session with the publisher's backend, and receive the publisher's boot decision. This requires the developer's approval and infrastructure. No publisher key belongs in the client, archive, GitHub workflow, or chat. Store distribution also requires the publisher to review Apple's platform and purchase rules for the distribution channel. [Valve authentication guide](https://partner.steamgames.com/doc/features/auth) · [Ownership endpoint requirements](https://partner.steamgames.com/doc/webapi/ISteamUser#CheckAppOwnership) · [Apple review guidelines](https://developer.apple.com/app-store/review/guidelines/#payments)

### Hosted diagnostics after the visibility change

Run [48814824732](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48814824732) ran on macOS and verified the archive. It stopped before menu recovery or Editor import and did not emit the particle-staging success marker. No new serialized-file or null-reference details were produced. The original four serialized inputs identify Unity 2022.3.62f2 with serialized format 22. The recovered project had headers on all 17 YAML settings files and no duplicates among 7,491 asset GUIDs.

Commit `217e79a` makes experimental particle staging nonfatal and reports the failure category. Run [48818282098](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48818282098) exercises that change. Start the next diagnosis from the reported serialization file kinds and Unity build frames when available.

### Shader reference follow-up

[Run 48818282098](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48818282098) reported two shader file load errors under Assets, followed by a NullReferenceException and player-script build failure. It exported no Xcode project. Particle staging used its baseline-missing fallback. The original menu opened with 25 roots and zero missing scripts, and the native save picker compiled.

The recovered project contained three stale native Shader pointers outside material files, targeting two of the six replaced stock shaders. The migration now updates the pointer type for those six GUIDs throughout Unity YAML, retaining file IDs and GUIDs. A private byte comparison verified the selective rewrites across 627 files. The Editor stock resources also passed the same 58-record Metal format validation locally and are now tried if iOS support has no copy. On the next hosted run check whether the two load errors disappear, whether the particle is staged and binds both materials, and whether player scripts progress to Xcode export. The original Windows Steam startup and ownership boundary still requires an authorized iOS integration for boot.

The hosted retry for the shader reference migration is [48864511601](https://github.com/SquirtleDev/schedule-1-iOS/actions/runs/48864511601) at `331d45b`. The GitHub owner is now `SquirtleDev`. Both workflow guards use the new canonical repository name and retain the trusted branch and temporary staging checks.

The original Steam manager's startup path calls SteamAPI.RestartAppIfNecessary and explicitly calls Application.Quit when its native Steam library is missing. The private adaptation retains that behavior. Even a successful Xcode export does not provide a supported boot path without the publisher-authorized startup and entitlement integration described above.

[Retry 48864511601](https://github.com/SquirtleDev/schedule-1-iOS/actions/runs/48864511601), job `150264024144`, cleared the two shader serialized-file load errors and the reported NullReferenceException. The particle reconstruction staged successfully with the Editor-resource baseline. Unity preserved the shader identity and bound both original materials, but reported three serialized passes against four in the reconstructed input. Rendering parity is still untested. The menu opened with 25 roots and zero missing scripts, all 94 stock materials bound, all 48 stock Metal stages compiled, and the picker compiled for ARM64.

The run failed before Xcode export. Its report contains ten unique errors and three assertions, with an “unsupported platform … for target …” message but no resolver errors, script compiler errors, or additional Unity stack frames. The filter did not retain the platform, target, or emitting component. If export diagnostics resume, capture only allowlisted public platform and target tokens and the emitting build phase from that message, then identify the missing particle pass by original serialized index and platform requirements. No native app or IPA was verified. Boot still requires the publisher-authorized native Steam startup and ownership path.

### Native platform error investigation

The exact Unity 2022.3.62f2 Linux Editor binary and symbols link the format string `Unsupported platform: couldn't get group name for target %i` to `GetBuildTargetGroupName(BuildTargetPlatform, bool)`. That message reproduces the earlier hosted log's normalized shape exactly. This is a verified Unity Editor source for a matching diagnostic, while the numeric value and the upstream caller on the hosted Mac still need confirmation.

- [48878526215](https://github.com/SquirtleDev/schedule-1-iOS/actions/runs/48878526215) at `bfbcd9e` records allowlisted textual platforms, exception types, sanitized build steps and Unity/IL2CPP frames.
- [48878857293](https://github.com/SquirtleDev/schedule-1-iOS/actions/runs/48878857293) at `dcd6cbf` recognizes the native Unity format string and records its numeric build target without reporting raw paths or stack arguments. Synthetic filter tests and Unity Editor API compilation passed locally.
- The four original particle passes are Universal Forward, DepthNormalsOnly, ShadowCaster, and GBuffer. GBuffer is the only one whose variants need MRT4, compute, random-write and MSAA texture samples simultaneously. The updated probe reports the four pass identities individually. It still requires both original menu materials to bind, and a pass-count mismatch does not stop native compilation.

A standalone iOS entitlement would need a publisher-issued iOS entitlement or a publisher-approved service that verifies Steam ownership independently of the client. Neither the Windows Steam library nor its documented macOS ARM64 build supplies an iPhoneOS runtime. The Steam startup code remains unchanged. Use the diagnostic run to address export first, then verify on-device startup with an authorized entitlement.

The first attempt of `48878857293` ended before checkout because GitHub could not assign a hosted macOS ARM64 runner. Attempt 2 retries the same commit. Static calls to Unity's native group-name routine include quality settings, texture importer settings, and Editor build target selection. The recovered project lists four quality levels, with a valid iPhone default index of 2, alongside legacy platform names and obsolete defaults that point past the available levels. Treat these as diagnosis candidates until the hosted log identifies the target and phase.

For the publisher integration, the original save manager and platform user ID access both call SteamManager.Initialized. A Steam-client-free startup must supply the publisher-approved entitlement and stable player identifier used by save initialization. It must also handle Steam-only calls reached from the menu, such as lobby and poll initialization, according to the publisher's iOS design.

### Attempt 2 of 48878857293 (status check, 2026-12-12)

GitHub reports attempt 2, job `150324205144`, completed with **failure**. Checkout, archive verification, and Editor/iOS module/AssetRipper installation succeeded. The step "Activate Unity and run the isolated private Editor and Xcode pipeline" failed. The allowlisted diagnostic report and staging cleanup steps both succeeded. This session could not read the job log because log access was not approved. As a result, the numeric build target, the emitting phase, and the per-pass particle report are **still unverified**. Next step: `gh run view 48878857293 --attempt 2 --job 150324205144 --log` and read the `unsupportedPlatforms` and particle pass entries from "Report allowlisted diagnostics".

The particle pass is unconfirmed. Hypothesis, unverified: GBuffer is the pass most likely to be dropped on iOS Metal because its variants need MRT4, compute, random-write, and MSAA texture samples together. Confirm this from the probe's per-pass identities before acting on it.

The local decoder in `build_diagnostics.py` now maps the remaining Unity 2022.3 `BuildTarget` IDs (25, 31, 33, 38–46). It also flags `obsoleteOrModuleTarget` for obsolete or module-gated IDs. Hypothesis, unverified: the native group-name error comes from a legacy per-platform entry such as an obsolete standalone ID or a console ID in quality or texture-importer settings. This edit has not been executed locally because running it was not approved. Run the synthetic filter tests before the next hosted retry.

### Attempt 2 log reviewed (2026-12-12)

Verified from the job log: the allowlisted report shows `normalizedMessages` containing "unsupported platform [detail] for target [detail]" once, but `unsupportedPlatforms` was empty. Neither decoder regex matched the real line. The native pattern accepted only an ASCII apostrophe and target IDs of up to 3 digits, and the generic pattern accepted only single-token platform names. `out.log` was absent, so the Editor-log pass had nothing to scan. The numeric target is therefore still unknown.

The particle probe reported `passes=3`, but by name only `DepthNormalsOnly` was present (Universal Forward, ShadowCaster and GBuffer were all false). Reconstruction probably renamed two of the passes, so name matching cannot tell which of the four is missing. The GBuffer hypothesis remains unverified.

Local fixes (uncommitted):
- `build_diagnostics.py`: the native pattern accepts `'`, `’` or a backtick and target IDs of up to 6 digits. A loose fallback keeps only allowlisted platform names and bare integers from any other "unsupported platform … for target …" line. Checked against synthetic inputs: path text is dropped.
- `StockMenuMetalProbe.cs` / `report_hosted.py`: per-pass `LightMode` tags are logged against an allowlist and reported as `particleLightModes`. These tags identify the pass role regardless of name. The C# has not been compiled locally.

Next: run the private workflow again on these changes, then read `unsupportedPlatforms[*].targetIds` and `particleLightModes`.

### Run 48901971891 (commit 67c25d6) and the Editor's message strings

Verified: the particle probe reported LightModes `[none]`, `DepthNormalsOnly` and `DepthOnly` for the 3 surviving passes, so `ShadowCaster` and `GBuffer` are absent. The unsupported-platform error was emitted under `UnityEditor.BuildPipeline:BuildPlayer`. The loose fallback matched it but kept no platform name or number.

The Linux 2022.3.62f2 Editor binary contains exactly three "Unsupported platform" messages. Only `unsupported platform: couldn't get group name for target %i` contains "for target", so the hosted message is this one. The decoder missed its number because it accepted at most 6 digits. Hypothesis: the value is an invalid or uninitialised `BuildTargetPlatform` (7–10 digits). The native pattern now accepts up to 10 digits. The next hosted run should report it as `targetId`.

### Offline iPhone export

See [test coverage and outstanding diagnostics](LinuxPreview/OFFLINE_CHECKS.md) for the later Menu, Tutorial and Main runs. The private macOS workflow template is in [LinuxPreview/ci](LinuxPreview/ci/private-ipa.yml). Keep the Unity export and binaries in private storage.
