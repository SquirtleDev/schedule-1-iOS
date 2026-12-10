using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ImportOriginalMenu
{
    public static void Run()
    {
        if (Application.unityVersion != "2022.3.62f2" ||
            !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            throw new BuildFailedException("Expected Unity 2022.3.62f2 with iOS Build Support.");
        const string menu = "Assets/Scenes/Menu.unity";
        var scene = EditorSceneManager.OpenScene(menu);
        var roots = scene.GetRootGameObjects();
        int missing = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Sum(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject));
        Debug.Log($"PRIVATE_MENU_IMPORT roots={roots.Length} missingScripts={missing}");
        if (roots.Length == 0 || missing > 0)
            throw new BuildFailedException("Original menu scene contains missing scripts or no roots.");

        var args = Environment.GetCommandLineArgs();
        int exportIndex = Array.IndexOf(args, "-privateMenuExport");
        if (exportIndex < 0)
            return;
        if (exportIndex + 1 == args.Length)
            throw new BuildFailedException("The private Xcode output path is missing.");
        string output = args[exportIndex + 1];

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
        PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { menu },
            target = BuildTarget.iOS,
            locationPathName = output,
            options = BuildOptions.StrictMode
        });
        if (report.summary.result != BuildResult.Succeeded ||
            !File.Exists(Path.Combine(output, "Unity-iPhone.xcodeproj", "project.pbxproj")))
            throw new BuildFailedException("Original menu iOS export failed: " + report.summary.result);
        Debug.Log("PRIVATE_MENU_XCODE_EXPORT_COMPLETE");
    }
}
