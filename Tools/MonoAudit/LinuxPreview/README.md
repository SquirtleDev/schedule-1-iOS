# Linux Editor menu preview

[Build 5 controls and verification](DEVICE_TESTS.md) · The earlier offline report covers build 4.

[Offline world tests, warnings and iPhone build status](OFFLINE_CHECKS.md)

Steps that made the AssetRipper-recovered original menu render in the Unity 2022.3.62f2 Linux Editor
(`unityci/editor:ubuntu-2022.3.62f2-ios-3`, OpenGL, Xvfb). Everything runs against a private work
directory outside Git (`$PREVIEW_ROOT`, laid out like the scratch run: `run1/menu-export/ExportedProject`,
`run1/removed-urp`, `rename/types.tsv`). These scripts are first-pass and path-specific. Steam is not
touched: the original startup and ownership checks still run and fail without the Steam client.

1. Licence: activate Unity Personal for the container with
   `Unity.Licensing.Client --activate-ulf --username … --password …`, keeping a fixed
   `--hostname`/`--mac-address` (see `unity-docker.sh`).
2. Recover: `PRIVATE_LINUX_EXPORT_ONLY=1 run_private.py … --archive <verified zip>`. It currently stops at
   the save-picker `xcrun` step on Linux; the project is complete by then.
3. Stock shaders: `stage_stock_shaders(project, work, <Editor>/Data)`.
4. Rename reserved assemblies: build `Rename.cs` with the Editor's Roslyn + `Unity.Cecil.dll`, run it on
   `Assets/Plugins` with the engine reference folders as extra search paths. Unity binds no classes from
   precompiled DLLs named `Assembly-CSharp`/`Assembly-CSharp-firstpass`.
5. Packages: move the precompiled Burst, URP, Core, ShaderGraph library, Mathematics and UnityEngine.UI DLLs
   to `removed-urp/`, add `com.unity.burst@1.8.21` and `com.unity.render-pipelines.universal@14.0.12` to the
   manifest, open the project once to resolve.
6. `ListTypes.exe removed-urp/*.dll > rename/types.tsv`, then `remap.py` (script refs → package scripts by
   Unity's MD4 class fileID) and `shaders.py` (recovered D3D-only shaders → same-named package shaders).
7. TextMeshPro: import the essential resources from `com.unity.textmeshpro@3.2.0-pre.6` (the game's DLL
   version; 3.0.x shaders draw 3.2 text at zero scale), retarget their `m_Script` refs to the plugin DLL
   (`fileID = MD4("s\0\0\0TMPro"+Class)`), and point recovered `TextMeshPro_*` shaders at them.
8. Custom Shader Graph materials (D3D-only, no graph source): fallback to URP Lit with `_Color`→`_BaseMap`,
   `_Normal`→`_BumpMap`. Lossy (emission and graph logic are lost).
9. Screenshot: copy `MenuScreenshot.cs` to `Assets/Editor/Shot/` and run
   `-batchmode -executeMethod MenuScreenshot.Run -shotOut menu.png --burst-disable-compilation` (not
   `-nographics`). It enters Play mode and renders the main camera with overlay canvases moved to camera space.
