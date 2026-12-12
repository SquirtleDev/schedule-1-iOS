using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MenuScreenshot
{
    const string Key = "MenuShotOut";
    static double start;
    static int shots;

    static MenuScreenshot()
    {
        if (string.IsNullOrEmpty(SessionState.GetString(Key, ""))) return;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) { start = EditorApplication.timeSinceStartup; EditorApplication.update += Tick; }
        };
        if (EditorApplication.isPlaying) { start = EditorApplication.timeSinceStartup; EditorApplication.update += Tick; }
    }

    public static void Run()
    {
        string output = System.Environment.GetCommandLineArgs().SkipWhile(a => a != "-shotOut").Skip(1).First();
        SessionState.SetString(Key, output);
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        double t = EditorApplication.timeSinceStartup - start;
        if (shots == 0 && t > 4) Capture(SessionState.GetString(Key, "").Replace(".png", "-4s.png"));
        if (shots == 1 && t > 10) { Capture(SessionState.GetString(Key, "").Replace(".png", "-urp.png"));
             }
        if (shots == 2 && t > 11) { Capture(SessionState.GetString(Key, "")); EditorApplication.update -= Tick; EditorApplication.Exit(0); }
    }

    static void Capture(string output)
    {
        shots++;
        if (shots == 2) foreach (var t in Resources.FindObjectsOfTypeAll<TMPro.TMP_Text>())
        {
            if (t.gameObject.scene.name == null) continue;
            var path = t.transform.name; var p = t.transform.parent; float alpha = 1; string inactive = "";
            for (var x = t.transform; x != null; x = x.parent) {
                var cg = x.GetComponent<CanvasGroup>(); if (cg) alpha *= cg.alpha;
                if (!x.gameObject.activeSelf && inactive == "") inactive = x.name; }
            while (p != null) { path = p.name + "/" + path; p = p.parent; }
            if (path.Contains("Home/Bank/Panel/NewGame/ButtonText") && t.enabled || path.EndsWith("Bank/Title/Text") || t.text.StartsWith("SCHEDULE")) {
                var mat = t.fontSharedMaterial; var rtx = (RectTransform)t.transform; var cr = t.canvasRenderer;
                Debug.Log($"TXTDIAG '{t.text}' font={(t.font ? t.font.name : "null")} atlas={(t.font && t.font.atlasTexture ? t.font.atlasTexture.width.ToString() : "null")} mat={(mat ? mat.name : "null")} shader={(mat ? mat.shader.name : "-")} supported={(mat ? mat.shader.isSupported : false)} color={t.color} rect={rtx.rect} world={rtx.position} scale={rtx.lossyScale} verts={t.textInfo?.characterCount} cull={cr.cull} cralpha={cr.GetAlpha()} canvas={(t.canvas ? t.canvas.name + "/" + t.canvas.renderMode : "none")}");
            }
            Debug.Log($"UIDUMP text='{t.text}' active={t.gameObject.activeInHierarchy} firstInactive='{inactive}' alpha={alpha:F2} enabled={t.enabled} path={path}");
        }
        const int w = 1920, h = 1080;
        var cameras = Object.FindObjectsOfType<Camera>().Where(c => c.enabled && c.gameObject.activeInHierarchy && c.targetTexture == null).OrderBy(c => c.depth).ToArray();
        Debug.Log($"MENU_SHOT t={EditorApplication.timeSinceStartup - start:F1} cameras={string.Join(",", cameras.Select(c => c.name))} graphics={SystemInfo.graphicsDeviceType}");
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var main = Camera.main ?? cameras.LastOrDefault();
        var changed = Object.FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && main != null).ToArray();
        foreach (var c in changed) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = main; c.planeDistance = main.nearClipPlane + 0.05f; }
        Canvas.ForceUpdateCanvases();
        foreach (var cam in cameras) { cam.targetTexture = rt; cam.aspect = (float)w / h; cam.Render(); cam.targetTexture = null; }
        foreach (var c in changed) c.renderMode = RenderMode.ScreenSpaceOverlay;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(output, tex.EncodeToPNG());
        Debug.Log("MENU_SHOT written " + Path.GetFileName(output));
    }
}
