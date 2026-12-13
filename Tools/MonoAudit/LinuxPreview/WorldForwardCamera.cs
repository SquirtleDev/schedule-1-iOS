using ScheduleOne.Instancing;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(9000)]
public sealed class WorldForwardCamera : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Register()
    {
        if (FindObjectOfType<WorldForwardCamera>()) return;
        var host = new GameObject("World camera compatibility");
        DontDestroyOnLoad(host);
        host.AddComponent<WorldForwardCamera>();
    }

    ScheduleOne.DevUtilities.OptimizedLight[] fixtures;
    float nextRefresh;
    void LocalLights(Vector3 eye)
    {
        if(fixtures==null || Time.unscaledTime>=nextRefresh)
        {
            nextRefresh=Time.unscaledTime+2;
            foreach(var rocker in FindObjectsOfType<ScheduleOne.Decoration.RockerSwitch>())
            {
                if(!rocker.GetComponentInParent<ScheduleOne.ObjectScripts.PackagingStation>()) continue;
                var indicator=rocker.GetComponentInChildren<Light>(true);
                if(!indicator || indicator.type!=LightType.Point) continue;
                // The indicator sits within centimetres of the counter. URP's inverse
                // square attenuation turns the original five-unit light into a flare.
                indicator.intensity=Mathf.Min(indicator.intensity,.018f);
                indicator.range=Mathf.Min(indicator.range,.12f);
            }
            fixtures=FindObjectsOfType<ScheduleOne.DevUtilities.OptimizedLight>();
        }
        foreach(var fixture in fixtures)
        {
            if(!fixture || !fixture.isActiveAndEnabled || !fixture.Enabled ||
               (fixture.transform.position-eye).sqrMagnitude>49) continue;
            var lamp=fixture.GetComponent<Light>();
            if(!lamp || lamp.type!=LightType.Spot) continue;
            lamp.enabled=true;

        }
    }
    Material mist;
    Mesh mistMesh;
    public void DrawMist(Camera camera,Color horizon)
    {
        if(!mist)
        {
            mist=new Material(Resources.Load<Shader>("DeviceMist"));
            mistMesh=new Mesh {name="Atmosphere"};
            mistMesh.vertices=new [] {new Vector3(-1,-1,0),new Vector3(-1,3,0),new Vector3(3,-1,0)};
            mistMesh.triangles=new []{0,1,2};
            mistMesh.bounds=new Bounds(Vector3.zero,Vector3.one*3000);
        }
        bool blocked=sun && Physics.Raycast(camera.transform.position,-sun.transform.forward,150f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        mist.SetFloat("_SunVisible",sun && !blocked ? 1f : 0f);
        mist.SetColor("_MistTint",horizon*.7f);
        mist.SetFloat("_MistDensity",.00155f);
        Graphics.DrawMesh(mistMesh,Matrix4x4.identity,mist,0,camera,0,null,false,false,false);
    }
    void OnDestroy()
    {
        if(mist) Destroy(mist);
        if(mistMesh) Destroy(mistMesh);
    }
    Renderer[] fogVolumes;
    void RouteFog(Camera camera)
    {
        if(previous!=camera || fogVolumes==null)
        {
            var volumes=new System.Collections.Generic.List<Renderer>();
            foreach(var r in FindObjectsOfType<MeshRenderer>(true))
                if(r.name=="Volumetric Fog Volume" || r.name=="Height Fog Global") volumes.Add(r);
            fogVolumes=volumes.ToArray();
        }
        // DeviceMist composites both fog effects against scene depth. Keep the
        // unsupported desktop passes from drawing the volume shell in magenta.
        foreach(var r in fogVolumes)
            if(r && r.sharedMaterial && (!r.sharedMaterial.shader.isSupported ||
                r.sharedMaterial.shader.name=="Hidden/InternalErrorShader" ||
                r.sharedMaterial.shader.name=="VolumetricFog2/VolumetricFog2DURP"))
                r.forceRenderingOff=true;
    }
    Camera previous;
    ScheduleOne.CharacterCreator.CharacterCreator creator;
    ScheduleOne.Cutscenes.IntroManager intro;
    bool creating, playingIntro;
    CameraClearFlags savedClear;
    Color savedColor;
    Camera portraitCamera;
    void CheckPresentation(Camera camera)
    {
        if(previous!=camera)
        {
            creator=FindObjectOfType<ScheduleOne.CharacterCreator.CharacterCreator>(true);
            intro=FindObjectOfType<ScheduleOne.Cutscenes.IntroManager>(true);
        }
        bool open=creator && creator.IsOpen;
        bool playing=intro && intro.isActiveAndEnabled && intro.IsPlaying;
        if(!open && portraitCamera)
        {
            portraitCamera.clearFlags=savedClear;
            portraitCamera.backgroundColor=savedColor;
            portraitCamera=null;
        }
        if(open && portraitCamera!=camera)
        {
            portraitCamera=camera;
            savedClear=camera.clearFlags;
            savedColor=camera.backgroundColor;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.12f,.12f,.13f);
        }
        if((open || playing) && (previous!=camera || open!=creating || playing!=playingIntro))
        {
            var planes=GeometryUtility.CalculateFrustumPlanes(camera);
            foreach(var renderer in FindObjectsOfType<MeshRenderer>())
            {
                if(!renderer.enabled || !GeometryUtility.TestPlanesAABB(planes,renderer.bounds)) continue;
                var material=renderer.sharedMaterial;
                if(!material || !material.shader || !material.shader.isSupported ||
                    material.shader.name=="Hidden/InternalErrorShader")
                    Debug.LogWarning("Presentation material "+renderer.name+" "+material+" "+renderer.bounds);
            }
        }
        creating=open;
        playingIntro=playing;
    }
    Volume grade;
    static Color ColorMax(Color value, Color minimum) => new Color(
        Mathf.Max(value.r,minimum.r),Mathf.Max(value.g,minimum.g),Mathf.Max(value.b,minimum.b));
    Light sun;
    WorldForest forest;
    public static void Configure(Camera camera)
    {
        var data=camera.GetUniversalAdditionalCameraData();
        data.SetRenderer(2);
        data.renderPostProcessing=true;
        data.volumeLayerMask=1<<31;
        data.requiresDepthTexture=true;
        data.renderShadows=true;
        camera.allowHDR=true;
        camera.allowMSAA=true;
    }
    void LateUpdate()
    {
        var scene = SceneManager.GetActiveScene().name;
        if (scene != "Main" && scene != "Tutorial") { previous=null; return; }
        var camera = Camera.main;
        if (!camera) return;
        if(scene=="Main") CheckPresentation(camera);
        RouteFog(camera);
        if (camera!=previous)
        {
            Configure(camera);
            if(!grade)
            {
                var host=new GameObject("World grading"){layer=31};
                grade=host.AddComponent<Volume>();
                grade.isGlobal=true;
                grade.priority=1000;
                // Start from the original profile and lift clipped shadows for mobile.
                var color=grade.profile.Add<ColorAdjustments>();
                color.postExposure.Override(-.009931207f);
                color.saturation.Override(40.499905f);
                color.contrast.Override(7f);
                var levels=grade.profile.Add<LiftGammaGain>();
                levels.lift.Override(new Vector4(1f,1f,1f,.012f));
                var bloom=grade.profile.Add<Bloom>();
                bloom.threshold.Override(1.240726f);
                bloom.intensity.Override(.74999994f);
            }
            previous=camera;
            Debug.Log("WORLD forward camera " + camera.name);
        }
        if(!forest && (Time.frameCount%15==0))
        {
            var manager=FindObjectOfType<InstancingManager>();
            if(manager) forest=manager.gameObject.AddComponent<WorldForest>();
        }
        if(!sun || !sun.isActiveAndEnabled || Time.frameCount%90==0)
        {
            sun=null;
            foreach(var light in FindObjectsOfType<Light>())
                if(light.type==LightType.Directional && light.isActiveAndEnabled &&
                    (!sun || light.intensity>sun.intensity)) sun=light;
        }
        if(sun)
        {
            RenderSettings.sun=sun;
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.87f;
            // Keep the original three sky colours, with indirect light under overhangs.
            var sky=RenderSettings.ambientSkyColor;
            var equator=RenderSettings.ambientEquatorColor;
            var ground=RenderSettings.ambientGroundColor;
            float daylight=Mathf.Clamp01(sun.intensity);
            var floor=new Color(.32f,.35f,.4f)*Mathf.Lerp(.38f,1f,daylight);
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=ColorMax(sky,floor*1.35f);
            RenderSettings.ambientEquatorColor=ColorMax(equator,floor);
            RenderSettings.ambientGroundColor=ColorMax(ground,floor*.8f);
        }
        var horizon=Shader.GetGlobalColor("_SkyLowerColor");
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogDensity=.00235f;
        horizon=Color.Lerp(horizon,Shader.GetGlobalColor("_SkyMiddleColor"),.39f);
        LocalLights(camera.transform.position);
        if(!creating) DrawMist(camera,horizon);
        RenderSettings.fogColor=(horizon.maxColorComponent>0 ? horizon.gamma : RenderSettings.ambientEquatorColor);
    }
}
