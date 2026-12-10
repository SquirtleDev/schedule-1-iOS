# Licensed private Mac workflow

The Schedule I repository is private. GitHub Actions logs and artifacts are still readable by people with repository access. The private importer writes the original assets, project, Editor logs and unsigned build to a local directory outside the repository. The code does not upload, cache, or commit any of those files.

The Google OAuth secrets configured in Codex Cloud belong to that environment. GitHub Actions cannot read them directly. The macOS preflight found all three Drive bindings absent. The Unity credentials already configured in Actions remain usable only through that environment's documented activation flow. The preflight requests activation on its own Mac and never writes an existing ULF into a different machine's license directory.

## Use a private Mac from an iPhone or a Windows PC

1. Connect to a Mac you or your friend controls, or an authorized dedicated cloud Mac, from the iPhone or PC using its remote desktop client. Do not use a shared public runner for the game logs. Keep at least 15 GiB free after Unity and Xcode are installed.
2. On the Mac, install Unity Hub and sign in with the Unity account that holds the entitlement. Use Hub to activate a license **on that Mac**, then install Editor **2022.3.62f2** from the Unity Download Archive with **iOS Build Support**. Install Xcode and open it once to finish setup if you intend to link an iOS binary.
3. On the same Mac, use normal Google Drive sign-in and download **the verified Mono ZIP** directly to a private directory. This option needs no OAuth secrets passed into a shell. An existing copy works if it matches the verified SHA-256 in the intake checkpoint. For automated download instead, configure GOOGLE_CLIENT_ID, GOOGLE_CLIENT_SECRET and GOOGLE_REFRESH_TOKEN in that Mac's private process secret store and omit the archive flag. Use credentials for the same Google OAuth client and authorized account. Neither Unity nor AssetRipper receives the Google OAuth variables.
4. Install Python 3.11 or later and AssetRipper **2.0.0** from the official release. For the ARM64 macOS archive, verify SHA-256 `237a6da404bf089c5e5c71a5a9a698c2ea580872292dfa5ce21e25fd1dbe9045` with `shasum -a 256 AssetRipper_mac_arm64.tar.xz`. If the Mac is Intel, use the x64 release and its listed SHA-256 instead.
5. From a Terminal on the Mac, authenticate to the private GitHub repo and check out `codex/schedule-i-mono-audit`. Run the import with local paths substituted below. The work directory must be new and outside the Git checkout.

```bash
git clone --branch codex/schedule-i-mono-audit https://github.com/dracomain64n63-maker/schedule-1-iOS.git
cd schedule-1-iOS
mkdir -p "$HOME/SchedulePrivate"
chmod 700 "$HOME/SchedulePrivate"
python3 -B Tools/MonoAudit/PrivateRunner/run_private.py \
  --unity "/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity" \
  --assetripper "/path/to/AssetRipper.GUI.Free" \
  --work "$HOME/SchedulePrivate/menu-import-1" \
  --archive "$HOME/SchedulePrivate/mono.zip"
```

The script verifies local Unity activation before reading the game. It verifies the archive, recovers the original menu, restores the two original gameplay DLLs without changing their Unity importer metadata, and tests whether the scene opens and contains missing scripts. It prints a diagnostic summary with compiler codes and counts only. The exact messages stay in `unity-license.log`, `assetripper.log` and `unity-menu.log` inside the work directory. A successful scene import is not a render or runtime test.

For a follow-up without repeating recovery, use a new work directory and supply `--project "$HOME/SchedulePrivate/menu-import-1/menu-export/ExportedProject"` instead of `--archive` and `--assetripper`. After the project imports, `--link-ios` attempts the same-host IL2CPP/Metal/ARM64 Xcode export and unsigned link. That does not sign an installable game. Keep raw logs on the Mac and share only redacted error lines or the summary.

## Static checks on the recovered menu

All 31 declared built-in package IDs and versions matched the installed Unity 2022.3.62f2 package metadata. The main gameplay assembly also directly references System.Windows.Forms, which was absent from both the recovered project plugins and the installed iPhoneOS engine module directory. The other unresolved names in that comparison are .NET framework references supplied through Unity's selected profile, so this check alone does not establish whether they resolve in the Editor. The package lock and rebuildable project-specific shader sources are still needed for a faithful Metal pipeline. No original Unity compiler error has been captured because the game project has yet to reach compilation on a licensed runner.

The two Editor methods compiled against the exact Unity reference assemblies with zero errors. The local automation passed fixtures for activation ordering, OAuth variable isolation, the loopback AssetRipper sequence, original DLL restoration with unchanged importer metadata, and compiler-code summaries. These tests did not run the original menu.

## GitHub-hosted macOS workflow

Run 48649018572 found GameCI v4's bundled Hub installer command incompatible with the updated Hub. Run 48649487704 installed the Editor and iOS module through checksum-pinned Unity CLI 1.3.0, activated Unity on that Mac through GameCI, and ran the Editor check successfully. Its first attempt reported that all three Google bindings were absent. The rerun passed both the OAuth metadata check and same-machine activation using the now-configured repository secrets.

The hosted original-menu job runs only in the private repository on codex/schedule-i-mono-audit. It uses read-only checkout permissions and repository OAuth secrets scoped only to the download step. It verifies the full archive in owner-only runner temporary storage. During same-machine GameCI activation, a separate child Editor performs the private import and optional link. Raw output stays in temporary files and only allowlisted diagnostics are reported. The job explicitly removes the private staging directory and has no cache or artifact uploads. A GitHub environment is not required for this branch-gated workflow.

The hosted job verified the full 2,354,796,957-byte archive against both Drive metadata and the pinned SHA-256. A separate private IL scan found that the Windows Forms and Ookii.Dialogs call sites in the main gameplay assembly are confined to three desktop file-picker methods (open file, open folder and save file). Steamworks has 64 direct managed calling methods, so the original platform integration remains a separate dependency from the file-picker adapter.

The first hosted run recovered the original menu and opened it in the licensed Editor. Unity reported 25 roots, zero missing scripts, zero C# compiler errors, and no package-resolution error. The iOS export did not produce an Xcode project. The filtered diagnostics in that revision did not identify the cause. The follow-up gives the trial a numeric iOS bundle version and explicit application ID, and reports Unity BuildReport counts and allowlisted failure categories.

A private cross-reference scan of the recovered menu found 20,193 external GUID occurrences with 729 local asset GUIDs and two Unity built-ins. It found no unresolved external GUID in that scan. The 107 directly referenced materials include 105 pointing to 12 exported compiled shader objects and two using Unity built-ins. Four of those 12 shader names match candidate stock URP source declarations and are referenced by 84 materials. Six carry Shader Graph names. The recovered shader folder contains no loose ShaderLab source files. Exact shader revisions, keyword variants and Metal output still require validation.

The retry reproduced the successful original menu import and isolated the export failure to assembly resolution. See the [hosted continuation checkpoint](HOSTED_CONTINUATION.md) for the exact filtered result and the next targeted diagnostic.

The hosted job provides CI diagnostics rather than a downloadable game. For a durable authorized test build, use the activated private Mac workflow above or a publisher-approved private delivery mechanism. The regular license cleanup on the hosted Mac is handled by GameCI.

- [First macOS preflight](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48649018572)
- [Mac preflight using the official Unity CLI](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48649487704)
- [Unity Download Archive](https://unity.com/releases/editor/archive)
- [AssetRipper 2.0.0](https://github.com/AssetRipper/AssetRipper/releases/tag/2.0.0)
- [Hosted original menu workflow](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48652491904)
- [Hosted menu export diagnostic retry](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48655621290)
