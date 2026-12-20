using System.Collections;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ScheduleOne.Persistence;

// The offline loader already owns scene activation, network startup, spawn,
// SaveManager and readiness. Only wrap the two existing covered waits.
[DefaultExecutionOrder(9900)]
public sealed class WorldLoading : MonoBehaviour
{
    public static bool Active => LoadBridge.Busy;
    public static bool Reduced {get; private set;}
    LoadManager manager;
    float sample;
    bool restoring;
    LoadManager awaitingReady;
    Profile profile;

#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern long DeviceFootprint();
#else
    static long DeviceFootprint()=>-1;
#endif
    public static void Mark(string phase)
    {
        long footprint=DeviceFootprint();
        Debug.Log($"Load {phase} frame={Time.frameCount} jobs={LoadBridge.Requests} footprintMB={(footprint<0?-1:footprint>>20)} allocatedMB={Profiler.GetTotalAllocatedMemoryLong()>>20} reservedMB={Profiler.GetTotalReservedMemoryLong()>>20} managedMB={Profiler.GetMonoUsedSizeLong()>>20} textureMB={Texture.currentTextureMemory>>20} nonStreamingMB={Texture.nonStreamingTextureMemory>>20} streamingBudgetMB={QualitySettings.streamingMipmapsMemoryBudget:F0} pendingMips={Texture.streamingTexturePendingLoadCount} graphicsMB={Profiler.GetAllocatedMemoryForGraphicsDriver()>>20}");
    }
    static int ProbeFormat()
    {
        // Six 16x16 faces. Prefer half-float to preserve the compute shader output.
        const GraphicsFormat hdr=GraphicsFormat.R16G16B16A16_SFloat;
        if(SystemInfo.IsFormatSupported(hdr,FormatUsage.Render) &&
           SystemInfo.IsFormatSupported(hdr,FormatUsage.LoadStore)) return (int)hdr;
        return (int)SystemInfo.GetCompatibleFormat(hdr,FormatUsage.LoadStore);
    }
    void Awake()
    {
        LoadBridge.ProbeFormat=ProbeFormat;
        LoadBridge.Interrupted=Restore;
        LoadBridge.Start=StartLoad;
        LoadBridge.Finish=Ready;
        LoadBridge.Phase=Mark;
        SceneManager.sceneLoaded+=Loaded;
    }
    void Loaded(Scene scene,LoadSceneMode mode)
    {
        if(!Active) return;
        Mark("activated "+scene.name);
        if(scene.name=="Menu") Restore();
    }
    object StartLoad(object delay)
    {
        if(Active) return delay;
        awaitingReady=null;
        manager=FindObjectOfType<LoadManager>();
        Mark("before transition");
        profile=new Profile();
        LoadBridge.Busy=true;
        sample=Time.realtimeSinceStartup+1;
        return Prepare(delay);
    }
    IEnumerator Prepare(object delay)
    {
        // Keep the game's real-time fade. Drop dashboard textures before the sweep.
        yield return null;
        if(Active)
        {
            Reduced=true;
            profile.Reduce();
            var cleanup=DeviceSettings.Cleanup();
            yield return delay;
            if(cleanup!=null && !cleanup.isDone) yield return cleanup;
            Mark("after unused asset sweep");
        }
        else yield return delay;
    }
    IEnumerator Ready(object delay)
    {
        if(Active)
        {
            restoring=true;
            Mark("player data and load callbacks complete");
            // The outgoing scene and the loader's short-lived data are now unreachable.
            // Reclaim them while still covered, before allocating full-resolution mips.
            yield return DeviceSettings.Cleanup();
            if(!Active) yield break;
            Mark("after world sweep");
            profile.Textures();
            yield return null;
            if(Active) profile.Restore();
            Reduced=false;
            yield return null;
        }
        // Keep the original covered settle period before the loader releases input.
        yield return new WaitForSecondsRealtime(2f);
        if(Active) { awaitingReady=manager; Restore(); }
    }
    void LateUpdate()
    {
        if(awaitingReady && awaitingReady.IsGameLoaded)
        {
            Mark("game ready");
            awaitingReady=null;
        }
        if(!Active) return;
        if(!manager || !manager.IsLoading) { Restore(); return; }
        if(!restoring) profile.CameraSettings();
        if(Time.realtimeSinceStartup<sample) return;
        sample=Time.realtimeSinceStartup+1;
        var local=ScheduleOne.PlayerScripts.Player.Local;
        Mark(manager.LoadStatus+" local="+(bool)local+" playerReady="+(local && local.PlayerLoaded));
    }
    void Restore()
    {
        if(!Active) return;
        try { profile.Restore(); }
        finally { profile=null; LoadBridge.Busy=restoring=Reduced=false; manager=null; }
        Mark("profile restored");
    }
    void OnDisable() => Restore();
    void OnDestroy()
    {
        SceneManager.sceneLoaded-=Loaded;
        Restore();
        LoadBridge.Start=LoadBridge.Finish=null;
        LoadBridge.ProbeFormat=null;
        LoadBridge.Interrupted=null;
        LoadBridge.Phase=null;
    }

#if UNITY_EDITOR
    public static void CheckProfile()
    {
        var test=new Profile();
        try {test.Reduce();test.Reduce();test.CameraSettings();}
        finally {test.Restore();test.Restore();}
        Debug.Log("CHECK12 loading graphics round trip");
    }
#endif
    internal sealed class Profile
    {
        readonly UniversalRenderPipelineAsset pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        readonly float scale,shadowDistance;
        readonly int samples,lights;
        readonly float budget=QualitySettings.streamingMipmapsMemoryBudget;
        readonly int revision=DeviceSettings.BudgetRevision;
        readonly int io=QualitySettings.streamingMipmapsMaxFileIORequests;
        readonly bool discard=Texture.streamingTextureDiscardUnusedMips;
        readonly int mip=QualitySettings.globalTextureMipmapLimit;
        readonly int aa=QualitySettings.antiAliasing;
        readonly float distance=QualitySettings.shadowDistance;
        readonly UnityEngine.ShadowQuality shadows=QualitySettings.shadows;
        readonly AnisotropicFiltering filtering=QualitySettings.anisotropicFiltering;
        readonly bool reflection=QualitySettings.realtimeReflectionProbes;
        readonly bool particles=QualitySettings.softParticles;
        readonly int rays=QualitySettings.particleRaycastBudget;
        readonly int pixelLights=QualitySettings.pixelLightCount;
        readonly ThreadPriority priority=Application.backgroundLoadingPriority;
        bool reduced,restored;
        UniversalAdditionalCameraData data;
        bool post,cast;
        AntialiasingMode cameraAA;
        internal Profile()
        {
            if(!pipeline) return;
            scale=pipeline.renderScale;
            shadowDistance=pipeline.shadowDistance;
            samples=pipeline.msaaSampleCount;
            lights=pipeline.maxAdditionalLightsCount;
        }
        internal void Reduce()
        {
            if(reduced || restored) return;
            reduced=true;
            Application.backgroundLoadingPriority=ThreadPriority.Low;
            QualitySettings.anisotropicFiltering=AnisotropicFiltering.Disable;
            QualitySettings.realtimeReflectionProbes=false;
            QualitySettings.softParticles=false;
            QualitySettings.particleRaycastBudget=0;
            QualitySettings.pixelLightCount=0;
            QualitySettings.shadows=UnityEngine.ShadowQuality.Disable;
            QualitySettings.shadowDistance=0;
            QualitySettings.antiAliasing=0;
            if(pipeline)
            {
                pipeline.renderScale=Mathf.Min(scale,.35f);
                pipeline.shadowDistance=0;
                pipeline.msaaSampleCount=1;
                pipeline.maxAdditionalLightsCount=0;
            }
            // A covered camera needs no speculative high-detail mip cache.
            if(QualitySettings.streamingMipmapsActive)
            {
                if(DeviceSettings.ProjectBudget>0)
                    QualitySettings.streamingMipmapsMemoryBudget=Mathf.Min(budget,DeviceSettings.ProjectBudget);
                Texture.streamingTextureDiscardUnusedMips=true;
                QualitySettings.streamingMipmapsMaxFileIORequests=Mathf.Max(1,io/4);
            }
            if(mip<3) QualitySettings.globalTextureMipmapLimit=3;
        }
        void RestoreCamera()
        {
            if(!data) return;
            data.renderPostProcessing=post;
            data.renderShadows=cast;
            data.antialiasing=cameraAA;
            data=null;
        }
        internal void CameraSettings()
        {
            if(!reduced || restored) return;
            var camera=Camera.main;
            if(!camera || camera.targetTexture) return;
            if(!data || data.gameObject!=camera.gameObject)
            {
                RestoreCamera();
                if(!camera.TryGetComponent(out data)) return;
                post=data.renderPostProcessing;
                cast=data.renderShadows;
                cameraAA=data.antialiasing;
            }
            data.renderPostProcessing=false;
            data.renderShadows=false;
            data.antialiasing=AntialiasingMode.None;
        }
        internal void Textures()
        {
            // Leave a newer system pressure response in place until its own recovery.
            if(revision==DeviceSettings.BudgetRevision)
                QualitySettings.streamingMipmapsMemoryBudget=budget;
            Texture.streamingTextureDiscardUnusedMips=discard;
            QualitySettings.streamingMipmapsMaxFileIORequests=io;
            if(QualitySettings.globalTextureMipmapLimit!=mip) QualitySettings.globalTextureMipmapLimit=mip;
        }
        internal void Restore()
        {
            if(!reduced || restored) return;
            Textures();
            RestoreCamera();
            Application.backgroundLoadingPriority=priority;
            QualitySettings.anisotropicFiltering=filtering;
            QualitySettings.realtimeReflectionProbes=reflection;
            QualitySettings.softParticles=particles;
            QualitySettings.particleRaycastBudget=rays;
            QualitySettings.pixelLightCount=pixelLights;
            QualitySettings.shadows=shadows;
            QualitySettings.shadowDistance=distance;
            QualitySettings.antiAliasing=aa;
            if(pipeline)
            {
                pipeline.renderScale=scale;
                pipeline.shadowDistance=shadowDistance;
                pipeline.msaaSampleCount=samples;
                pipeline.maxAdditionalLightsCount=lights;
            }
            restored=true;
            bool match=(revision!=DeviceSettings.BudgetRevision || QualitySettings.streamingMipmapsMemoryBudget==budget) &&
                QualitySettings.streamingMipmapsMaxFileIORequests==io && Texture.streamingTextureDiscardUnusedMips==discard &&
                QualitySettings.globalTextureMipmapLimit==mip && Application.backgroundLoadingPriority==priority &&
                QualitySettings.anisotropicFiltering==filtering && QualitySettings.realtimeReflectionProbes==reflection &&
                QualitySettings.softParticles==particles && QualitySettings.particleRaycastBudget==rays &&
                QualitySettings.pixelLightCount==pixelLights && QualitySettings.shadows==shadows &&
                QualitySettings.shadowDistance==distance && QualitySettings.antiAliasing==aa &&
                (!pipeline || (pipeline.renderScale==scale && pipeline.shadowDistance==shadowDistance &&
                 pipeline.msaaSampleCount==samples && pipeline.maxAdditionalLightsCount==lights));
            if(!match) Debug.LogError("Loading graphics restore mismatch");
        }
    }
}
