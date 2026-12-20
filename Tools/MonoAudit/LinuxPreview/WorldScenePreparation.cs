#if UNITY_IOS
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class WorldScenePreparation : IProcessSceneWithReport
{
    public int callbackOrder=>0;
    static readonly HashSet<string> candidates=new HashSet<string>{
        "@GameInput","@DevUtilities","@ConfigurationService","@Persistence","@Audio","@Music",
        "@Settings","@UIScreenManager","@Registry","@GamepadPointer","@LobbyInterface","@Lobby",
        "LobbyInterface","FullScreenFade","@LoadingScreen"
    };

    static bool Persistent(MonoBehaviour service)
    {
        if(!service) return false;
        if(service.GetType().FullName=="ScheduleOne.FullscreenFade") return true;
        for(var t=service.GetType();t!=null;t=t.BaseType)
            if(t.IsGenericType && t.GetGenericTypeDefinition().FullName=="ScheduleOne.DevUtilities.PersistentSingleton`1")
                return true;
        return false;
    }

    public void OnProcessScene(Scene scene,BuildReport report)
    {
        if(report==null || report.summary.platform!=BuildTarget.iOS) return;
        Prepare(scene);
    }
    public static void Prepare(Scene scene)
    {
        int guards=0,boxes=0,mirrored=0;
        var services=new List<MonoBehaviour>();
        var nodes=new List<Transform>();
        var components=new List<Component>();
        foreach(var root in scene.GetRootGameObjects())
        {
            root.GetComponentsInChildren(true,nodes);
            foreach(var node in nodes)
            {
                // Curvy calls DontDestroyOnLoad in Awake, which requires a root.
                if(node.name=="_CurvyGlobal_" && node.parent && node.childCount==0 &&
                    node.GetComponent("CurvyGlobalManager")) node.SetParent(null,true);
                if(candidates.Contains(node.name) && !node.GetComponent<DeviceLifetime>())
                {
                    node.GetComponents(services);
                    services.RemoveAll(s=>!Persistent(s));
                    if(services.Count>0)
                    {
                        node.gameObject.AddComponent<DeviceLifetime>().services=services.ToArray();
                        guards++;
                    }
                }
                if(scene.name=="Menu" || !node.TryGetComponent<BoxCollider>(out var box)) continue;
                var size=box.size;
                if(size.x<0 || size.y<0 || size.z<0)
                {
                    box.size=new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));
                    boxes++;
                }
                if(node.localToWorldMatrix.determinant>=0) continue;
                mirrored++;
                // Only an isolated collision leaf may be reflected. Negating the
                // same center coordinate preserves all eight world-space corners.
                if(node.childCount!=0 || !node.gameObject.isStatic) continue;
                node.GetComponents(components);
                if(components.Count!=2) continue;
                var scale=node.localScale;
                var center=box.center;
                scale.x=-scale.x;
                center.x=-center.x;
                node.localScale=scale;
                box.center=center;
                boxes++;
                mirrored--;
            }
        }
        Debug.Log($"WORLD {scene.name} lifetime groups={guards} corrected boxes={boxes} retained mirrored boxes={mirrored}");
    }
}
#endif
