#if UNITY_IOS
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;
using UnityEngine.Rendering;

public static class WorldIOSBuild
{
    static void RegisterCurvyLoaders()
    {
        const string prefix="FluffyUnderware.Curvy.Generator.CG";
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        var assembly=System.Reflection.Assembly.Load("ScheduleOne.Firstpass");
        var handler=assembly.GetType(prefix+"ResourceHandler",true);
        var cache=(System.Collections.IDictionary)handler.GetField("resourceLoadersCache",flags).GetValue(null);
        foreach (var key in new[]{"Shape","Mesh","Spline"})
        {
            if (cache.Contains(key)) continue;
            assembly.GetType(prefix+key+"ResourceLoader",true)
                .GetMethod("InitializeOnLoad",flags).Invoke(null,null);
            if (!cache.Contains(key)) throw new BuildFailedException("Failed to register "+key);
        }
        Debug.Log("WORLD Curvy loaders ready");
    }

    [MenuItem("Private Preview/Export iOS world")]
    public static void Export()
    {
        DeviceMasks.Restore();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            throw new BuildFailedException("Select the iOS build target first.");
        var scenes = new[] {"Menu", "Main", "Tutorial"}
            .Select(name => "Assets/Scenes/" + name + ".unity").ToArray();
        foreach (var path in scenes.Concat(new[]{
            "Assets/StreamingAssets/DefaultSave/Money.json",
            "Assets/Plugins/PrivateWorld.Keyboard.dll",
            "Assets/Shader/DeviceSky.shader",
            "Assets/DeviceClouds.shader",
            "Assets/DeviceOcean.shader",
            "Assets/DevicePines.shader",
            "Assets/Resources/DeviceMist.shader",
            "Assets/Resources/DeviceParticles.shader",
            "Assets/DeviceAgent.cs",
            "Assets/DeviceEffects.cs",
            "Assets/WorldTouchPad.cs","Assets/ControlEditor.cs","Assets/WorldLoading.cs","Assets/Plugins/LoadBridge.dll","Assets/RoadDust.cs",
            "Assets/DeviceMenu.cs",
            "Assets/DeviceSettings.cs","Assets/DeviceFace.shader","Assets/DeviceBeam.shader","Assets/Resources/DeviceUI/Controls11.bytes","Assets/DeviceDashboard.cs","Assets/DeviceFeedback.cs","Assets/DeviceCoverage.shader","Assets/DeviceTarget.shader",
            "Assets/DeviceAvatar.shader",
            "Assets/DeviceLiquid.shader",
            "Assets/Plugins/TutorialStorage.dll",
            "Assets/Resources/DeviceUI/Extended logo with shadow.asset",
            "Assets/Resources/DeviceUI/S1 Logo Whiteout.asset",
            "Assets/WorldForwardCamera.cs",
            "Assets/TutorialStart.cs",
            "Assets/StreamingAssets/DefaultTutorialSave/GenericSaveables.json",
            "Assets/StreamingAssets/DefaultTutorialSave/Players/Player_0/Inventory.json",
            "Assets/StreamingAssets/DefaultTutorialSave/Players/Player_0/Appearance.json",
            "Assets/StreamingAssets/DefaultTutorialSave/Players/Player_0/Variables.json",
            "Assets/WorldForest.cs",
            "Assets/Resources/instancing/PineTransforms.bytes",
            "Assets/Plugins/PrivateIOS.SavePicker.dll",
            "Assets/Plugins/iOS/ScheduleDocumentPicker.mm",
            "Assets/Plugins/ScheduleOne.Effects.dll",
            "Assets/ComputeShader/InstancingShader.compute"}))
            if (!File.Exists(path)) throw new BuildFailedException("Missing " + path);
        if (!Directory.Exists("Assets/StreamingAssets/DefaultTutorialSave") ||
            File.Exists("Assets/Plugins/Ookii.Dialogs.dll"))
            throw new BuildFailedException("Incorrect iOS staging");
        string output = Environment.GetEnvironmentVariable("PRIVATE_WORLD_XCODE");
        if (string.IsNullOrEmpty(output))
            output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Xcode-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));
        if (!Path.IsPathRooted(output) || Directory.Exists(output) || File.Exists(output))
            throw new BuildFailedException("Use a new absolute path for PRIVATE_WORLD_XCODE");
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS,"com.monoaudit.privateworld");
        PlayerSettings.bundleVersion = "0.4.7.8";
        PlayerSettings.iOS.buildNumber = "14";
        PlayerSettings.iOS.targetOSVersionString = "16.0";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(BuildTargetGroup.iOS,1);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS,new[]{GraphicsDeviceType.Metal});
        foreach(var name in new[]{"rv_Main_AlbedoTransparency","rv_Interior_AlbedoTransparency","bungalow_exterior_Base_Color"})
        {
            var map=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture2D/"+name+".png");
            if(!map || map.width!=4096 || map.height!=4096)
                throw new BuildFailedException("Expected 4096x4096 for "+name+", got "+map?.width+"x"+map?.height);
            Debug.Log($"WORLD texture {name} {map.width}x{map.height} {map.format}");
        }
        RegisterCurvyLoaders();
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=scenes, target=BuildTarget.iOS, locationPathName=output, options=BuildOptions.None
        });
        if (report.summary.result!=BuildResult.Succeeded)
            throw new BuildFailedException("World export failed with "+report.summary.totalErrors+" errors");
        var pathToProject=PBXProject.GetPBXProjectPath(output);
        var project=new PBXProject();
        project.ReadFromFile(pathToProject);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(),"UniformTypeIdentifiers.framework",false);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(),"CoreHaptics.framework",false);
        project.WriteToFile(pathToProject);
        var plist=new PlistDocument();
        var info=Path.Combine(output,"Info.plist");
        plist.ReadFromFile(info);
        plist.root.SetString("NSLocalNetworkUsageDescription","Host or join a game with another device on your local Wi-Fi network.");
        plist.root.SetBoolean("UIFileSharingEnabled",true);
        plist.root.SetBoolean("LSSupportsOpeningDocumentsInPlace",true);
        plist.root.SetBoolean("CADisableMinimumFrameDurationOnPhone",true);
        plist.WriteToFile(info);
        Debug.Log("WORLD Xcode project exported to "+output);
    }
}
#endif
