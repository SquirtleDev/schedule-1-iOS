using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Linq;
using System.IO;

// Run only in a dedicated batch-mode preview project.
public static class WorldTest
{
    static double start;
    static int ticks;
    static bool oldEnabled;
    static EnterPlayModeOptions oldOptions;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch mode required");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        Debug.Log($"WORLD opened roots={scene.rootCount} objects={Object.FindObjectsOfType<Transform>(true).Length} renderers={Object.FindObjectsOfType<Renderer>(true).Length}");
        var kernel = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/ComputeShader/InstancingShader.compute");
        Debug.Log("WORLD instancing kernel=" + (kernel && kernel.HasKernel("CSMain")));
        Debug.Log("WORLD edit roots="+string.Join(",",scene.GetRootGameObjects().Select(r=>r.name+"="+r.activeSelf)));
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            var editorView = new GameObject("Editor survey").AddComponent<Camera>();
            editorView.enabled = false;
            editorView.transform.SetPositionAndRotation(new Vector3(0,100,-110), Quaternion.Euler(38,0,0));
            editorView.farClipPlane = 700;
            try { Capture(editorView,"editor-overview.png"); }
            catch(System.Exception ex) { Debug.LogException(ex); }
            finally { Object.DestroyImmediate(editorView.gameObject); }
        }
        oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableSceneReload | EnterPlayModeOptions.DisableDomainReload;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        if (++ticks == 1)
        {
            start = EditorApplication.timeSinceStartup;
            Debug.Log("WORLD play entered");
        }
        EditorApplication.QueuePlayerLoopUpdate();
        var elapsed = EditorApplication.timeSinceStartup - start;
        if (ticks != 5 && elapsed < 25) return;
        var scene = SceneManager.GetActiveScene();
        var renderers = Object.FindObjectsOfType<Renderer>();
        Debug.Log($"WORLD tick={ticks} frame={Time.frameCount} scene={scene.name} roots={scene.rootCount} activeRenderers={renderers.Length} cameras={string.Join(",",Camera.allCameras.Select(c=>c.name))} main={Camera.main}");
        Debug.Log("WORLD play roots="+string.Join(",",scene.GetRootGameObjects().Select(r=>r.name+"="+r.activeSelf))+" total renderers="+Object.FindObjectsOfType<Renderer>(true).Length);
        if (elapsed < 25) return;
        EditorApplication.update -= Tick;
        EditorSettings.enterPlayModeOptions = oldOptions;
        EditorSettings.enterPlayModeOptionsEnabled = oldEnabled;
        int result = 0;
        try
        {
            if (scene.name != "Main" || renderers.Length == 0) result = 2;
            else if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (Camera.main && Camera.main.isActiveAndEnabled) Capture(Camera.main, "main-camera.png");
                else result = 3;
                // Separate diagnostic view, never treated as proof of a spawned player.
                var view = new GameObject("Preview overview").AddComponent<Camera>();
                view.enabled = false;
                view.transform.SetPositionAndRotation(new Vector3(0,100,-110), Quaternion.Euler(38,0,0));
                view.farClipPlane = 700;
                Capture(view, "overview.png");
            }
        }
        catch (System.Exception ex) { Debug.LogException(ex); result = 4; }
        EditorApplication.Exit(result);
    }

    static void Capture(Camera camera, string name)
    {
        var previous = camera.targetTexture;
        var active = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(960,540,24);
        var image = new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0,0,960,540),0,0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Application.dataPath,"../..",name), image.EncodeToPNG());
            Debug.Log("WORLD captured " + name);
        }
        finally
        {
            camera.targetTexture = previous;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(image);
        }
    }
}
