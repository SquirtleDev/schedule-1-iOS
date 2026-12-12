#if UNITY_IOS
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

// Resolve the recovered VideoPlayers even when the host Editor cannot import QuickTime.
public sealed class TutorialMediaBuild : IProcessSceneWithReport
{
    public int callbackOrder => 0;
    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.iOS) return;
        int count = 0;
        foreach (var video in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<VideoPlayer>(true)))
        {
            string target = Path.GetFileName(AssetDatabase.GetAssetPath(video.targetTexture));
            string file;
            switch (target)
            {
                case "Pick up tutorial texture.renderTexture": file="pickup.mp4"; break;
                case "Body search tutorial texture.renderTexture": file="search.mp4"; break;
                default: continue;
            }
            if (!File.Exists(Path.Combine("Assets/StreamingAssets/TutorialMedia",file)))
                throw new BuildFailedException("Missing tutorial media "+file);
            var binding=video.gameObject.AddComponent<StreamingTutorial>();
            binding.fileName=file;
            binding.autoStart=video.playOnAwake;
            video.playOnAwake=false;
            video.clip=null;
            count++;
        }
        int expected = scene.name=="Main" ? 2 : scene.name=="Tutorial" ? 3 : 0;
        if (count != expected) throw new BuildFailedException("Unexpected tutorial player count in "+scene.name+": "+count);
        UnityEngine.Debug.Log("WORLD tutorial media "+scene.name+" "+count);
    }
}
#endif
