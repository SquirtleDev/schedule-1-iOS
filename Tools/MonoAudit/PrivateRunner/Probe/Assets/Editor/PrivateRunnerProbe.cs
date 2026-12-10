using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class PrivateRunnerProbe
{
    public static void Verify()
    {
        if (Application.unityVersion != "2022.3.62f2" ||
            !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            throw new BuildFailedException("Expected Unity 2022.3.62f2 with iOS Build Support.");
        Debug.Log("PRIVATE_RUNNER_UNITY_EDITOR_READY");
    }
}
