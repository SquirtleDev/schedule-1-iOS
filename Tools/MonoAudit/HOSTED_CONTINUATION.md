# Hosted original-menu continuation checkpoint

## Resume state

- Branch: `codex/schedule-i-mono-audit`.
- Latest tested implementation commit: `fd58e7e898bd8e67897428b72f4a460d2b741429`. Hosted recovery/import was introduced at `b87f84605cb2d851c16908ad16e387d5d6502e17`. Documentation commits after the tested implementation preserve the same pipeline.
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
