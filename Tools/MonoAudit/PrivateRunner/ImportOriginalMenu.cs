using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ImportOriginalMenu
{
    [Serializable]
    private sealed class BuildDiagnostic
    {
        public string kind;
        public string message;
        public string stack;
        public string step;
    }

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
        int shaderCheck = Array.IndexOf(args, "-privateStockMetalCheck");
        if (shaderCheck >= 0 && (shaderCheck + 1 == args.Length || !StockMenuMetalProbe.Verify(args[shaderCheck + 1])))
            throw new BuildFailedException("The stock shader Metal probe did not pass.");
        int particleCheck = Array.IndexOf(args, "-privateParticleMetalCheck");
        if (particleCheck >= 0 && (particleCheck + 1 == args.Length ||
                                  !StockMenuMetalProbe.VerifySerializedParticle(args[particleCheck + 1])))
            Debug.LogWarning("The serialized particle shader did not pass the original material binding check.");
        int exportIndex = Array.IndexOf(args, "-privateMenuExport");
        if (exportIndex < 0)
            return;
        if (exportIndex + 1 == args.Length)
            throw new BuildFailedException("The private Xcode output path is missing.");
        string output = args[exportIndex + 1];

        // AssetRipper preserves the Windows release label, which is not an iOS
        // short version string. These identifiers apply only to this private build.
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.monoaudit.privateoriginalmenu");
        PlayerSettings.bundleVersion = "0.4.7";
        PlayerSettings.iOS.buildNumber = "1";
        PlayerSettings.iOS.targetOSVersionString = "16.0";
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
        PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1);
        Debug.Log("PRIVATE_MENU_XCODE_EXPORT_STARTED");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { menu },
            target = BuildTarget.iOS,
            locationPathName = output,
            options = BuildOptions.StrictMode
        };
        var report = BuildWithPrivateDiagnostics(options);
        Debug.Log($"PRIVATE_MENU_BUILD_REPORT result={report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings}");
        if (report.summary.result != BuildResult.Succeeded ||
            !File.Exists(Path.Combine(output, "Unity-iPhone.xcodeproj", "project.pbxproj")))
            throw new BuildFailedException("Original menu iOS export failed: " + report.summary.result);
        if (File.Exists(Path.Combine(Application.dataPath, "Plugins/iOS/ScheduleDocumentPicker.mm")))
        {
            var projectFile = PBXProject.GetPBXProjectPath(output);
            var project = new PBXProject();
            project.ReadFromFile(projectFile);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "UniformTypeIdentifiers.framework", false);
            project.WriteToFile(projectFile);
        }
        Debug.Log("PRIVATE_MENU_XCODE_EXPORT_COMPLETE");
    }

    private static BuildReport BuildWithPrivateDiagnostics(BuildPlayerOptions options)
    {
        var file = Path.Combine(Path.GetDirectoryName(options.locationPathName), "build-errors.jsonl");
        var gate = new object();
        using (var stream = new StreamWriter(file))
        {
            bool active = true;
            void Write(string message, string stack, LogType kind, string step = null)
            {
                if (kind != LogType.Error && kind != LogType.Exception && kind != LogType.Assert)
                    return;
                lock (gate)
                {
                    if (!active)
                        return;
                    stream.WriteLine(JsonUtility.ToJson(new BuildDiagnostic
                    {
                        kind = kind.ToString(),
                        message = message,
                        stack = stack,
                        step = step
                    }));
                    stream.Flush();
                }
            }
            Application.LogCallback capture = (message, stack, kind) => Write(message, stack, kind);
            var diagnosticTypes = new[] { LogType.Error, LogType.Exception, LogType.Assert };
            var previousStackModes = diagnosticTypes.Select(Application.GetStackTraceLogType).ToArray();
            foreach (var kind in diagnosticTypes)
                Application.SetStackTraceLogType(kind, StackTraceLogType.Full);
            Application.logMessageReceivedThreaded += capture;
            try
            {
                var report = BuildPipeline.BuildPlayer(options);
                foreach (var step in report.steps)
                foreach (var message in step.messages)
                    Write(message.content, null, message.type, step.name);
                return report;
            }
            finally
            {
                Application.logMessageReceivedThreaded -= capture;
                for (int index = 0; index < diagnosticTypes.Length; index++)
                    Application.SetStackTraceLogType(diagnosticTypes[index], previousStackModes[index]);
                lock (gate)
                    active = false;
            }
        }
    }
}
