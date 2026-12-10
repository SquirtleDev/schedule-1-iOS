using System;
using System.Diagnostics;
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
        UnityEngine.Debug.Log("PRIVATE_RUNNER_UNITY_EDITOR_READY");
    }

    public static void RunPrivateMenu()
    {
        Verify();
        var workspace = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE");
        var stage = Environment.GetEnvironmentVariable("PRIVATE_JOB_DIR");
        if (string.IsNullOrEmpty(workspace) || string.IsNullOrEmpty(stage))
            throw new BuildFailedException("Private menu staging configuration is missing.");

        var start = new ProcessStartInfo("/bin/bash", "Tools/MonoAudit/PrivateRunner/run-hosted.sh")
        {
            WorkingDirectory = workspace,
            UseShellExecute = false
        };
        // Do not forward any child Editor/game log to GameCI's outer Editor log.
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using (var process = new Process { StartInfo = start })
        {
            process.OutputDataReceived += (_, __) => { };
            process.ErrorDataReceived += (_, __) => { };
            if (!process.Start())
                throw new BuildFailedException("Could not start the private menu pipeline.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new BuildFailedException("The private menu pipeline failed. See the sanitized workflow summary.");
        }
    }
}
