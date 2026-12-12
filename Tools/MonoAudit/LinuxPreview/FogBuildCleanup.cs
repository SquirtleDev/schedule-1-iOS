#if UNITY_IOS
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using VolumetricFogAndMist2;

// The recovered effect treats its private material caches as disposable on scene unload.
// A cache can point at a project asset when a scene loads in the Editor.
public sealed class FogBuildCleanup : IProcessSceneWithReport
{
    public int callbackOrder => int.MaxValue;
    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.iOS) return;
        int cleared = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var fog in root.GetComponentsInChildren<VolumetricFog>(true))
        foreach (var name in new[] {"fogMat", "distantFogMat"})
        {
            var field = typeof(VolumetricFog).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null || field.IsDefined(typeof(SerializeField), false))
                throw new BuildFailedException("Unexpected fog material cache " + name);
            if (!EditorUtility.IsPersistent(field.GetValue(fog) as Material)) continue;
            field.SetValue(fog, null);
            cleared++;
        }
        Debug.Log("WORLD protected fog materials in " + scene.name + " " + cleared);
    }
}
#endif
