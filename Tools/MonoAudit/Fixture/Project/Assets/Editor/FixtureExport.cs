using System;
using System.IO;
using MonoAuditFixture;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FixtureExport
{
    private const string Scene = "Assets/Fixture.unity";
    private const string Plugin = "Assets/Plugins/MonoAuditFixture.dll";

    public static void Run()
    {
        if (Application.unityVersion != "2022.3.62f2" ||
            !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            throw new BuildFailedException("Unity 2022.3.62f2 with iOS support is required.");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var obj = new GameObject("Precompiled serialized component");
        var component = obj.AddComponent<SerializedFixture>();
        var data = new SerializedObject(component);
        data.FindProperty("seed").intValue = 41;
        data.ApplyModifiedPropertiesWithoutUndo();
        if (!EditorSceneManager.SaveScene(scene, Scene))
            throw new BuildFailedException("Failed to save the fixture scene.");

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        EditorSceneManager.OpenScene(Scene);
        component = UnityEngine.Object.FindObjectOfType<SerializedFixture>();
        if (component == null || component.Evaluate() != 125 ||
            AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(component)) != Plugin)
            throw new BuildFailedException("Failed to reload the DLL component and its serialized field.");
        Debug.Log("MONO_AUDIT_FIXTURE_SERIALIZED_REFERENCE_OK");

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.nightshiftmarket.monoauditfixture");
        PlayerSettings.iOS.targetOSVersionString = "16.0";
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
        PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1);
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-customBuildPath");
        if (index < 0 || index + 1 == args.Length)
            throw new BuildFailedException("Pass the export path with -customBuildPath.");
        string path = args[index + 1];

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = path,
            target = BuildTarget.iOS,
            options = BuildOptions.StrictMode,
        });
        if (report.summary.result != BuildResult.Succeeded ||
            !File.Exists(Path.Combine(path, "Unity-iPhone.xcodeproj", "project.pbxproj")))
            throw new BuildFailedException("iOS fixture export failed: " + report.summary.result);
        Debug.Log("MONO_AUDIT_FIXTURE_XCODE_EXPORTED");
    }
}
