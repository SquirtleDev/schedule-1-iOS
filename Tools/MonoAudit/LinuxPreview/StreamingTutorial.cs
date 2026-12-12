using System.IO;
using UnityEngine;
using UnityEngine.Video;

[RequireComponent(typeof(VideoPlayer))]
public sealed class StreamingTutorial : MonoBehaviour
{
    public string fileName;
    public bool autoStart;

    void Awake()
    {
        var video = GetComponent<VideoPlayer>();
        video.source = VideoSource.Url;
        video.url = Path.Combine(Application.streamingAssetsPath, "TutorialMedia", fileName);
    }

    void OnEnable()
    {
        var video = GetComponent<VideoPlayer>();
        if (autoStart && video.enabled) video.Play();
    }
}
