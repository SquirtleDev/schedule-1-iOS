using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class NewGameTest
{
    const string Key="NewGameTest.Pending";
    static bool loadShot;
    static int introShots;
    static float nextIntroShot;
    // Diagnostic only. Restore every renderer before returning to the player loop.
    static bool introChecked,creatorChecked;
    static void Isolate(Camera eye,string label)
    {
        var candidates=Resources.FindObjectsOfTypeAll<Renderer>().Where(r=>r.gameObject.scene.IsValid() && r.gameObject.activeInHierarchy && r.enabled && !r.forceRenderingOff &&
            (eye.cullingMask & (1<<r.gameObject.layer))!=0).ToArray();
        var original=eye.targetTexture;
        var active=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(192,96,24);
        var sample=new Texture2D(192,96,TextureFormat.RGB24,false);
        try
        {
            eye.targetTexture=rt;
            int Measure()
            {
                eye.Render();
                RenderTexture.active=rt;
                sample.ReadPixels(new Rect(0,0,192,96),0,0);
                sample.Apply();
                return sample.GetPixels32().Count(c=>c.r>210 && c.b>210 && c.g<40);
            }
            int full=Measure();
            foreach(var r in candidates) r.forceRenderingOff=true;
            int empty=Measure();
            Debug.Log($"ISOLATE {label} count={candidates.Length} full={full} empty={empty}");
            if(empty>full/2 || full<10 || candidates.Length==0) return;
            int lo=0, hi=candidates.Length;
            while(hi-lo>1)
            {
                int mid=(lo+hi)/2;
                for(int j=lo;j<mid;j++) candidates[j].forceRenderingOff=false;
                int count=Measure();
                for(int j=lo;j<mid;j++) candidates[j].forceRenderingOff=true;
                if(count>5) hi=mid; else lo=mid;
            }
            var item=candidates[lo];
            item.forceRenderingOff=false;
            Debug.Log($"ISOLATE {label} single={Measure()} {item.GetType()} {PathOf(item.transform)} "+
                string.Join(",",item.sharedMaterials.Select(m=>m?m.name+"/"+m.shader.name:"missing")));
        }
        finally
        {
            foreach(var r in candidates) if(r) r.forceRenderingOff=false;
            eye.targetTexture=original;
            RenderTexture.active=active;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(sample);
        }
    }
    static bool Headless => SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null;
    static void ScreenCheck(string name)
    {
        if(Headless) return;
        var eye=Camera.main;
        if(!eye) eye=Object.FindObjectsOfType<Camera>().Where(c=>c.enabled && !c.targetTexture).OrderByDescending(c=>c.depth).FirstOrDefault();
        if(!eye) return;
        int w=1280,h=592;
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        var prev=RenderTexture.active;
        var target=eye.targetTexture;
        float aspect=eye.aspect;
        var overlays=Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            eye.targetTexture=rt;eye.aspect=(float)w/h;
            foreach(var c in overlays) {c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=eye;c.planeDistance=eye.nearClipPlane+.05f;}
            Canvas.ForceUpdateCanvases();
            eye.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,w,h),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Application.persistentDataPath,name+".png"),tex.EncodeToPNG());
            int pink=tex.GetPixels32().Count(c=>c.r>240 && c.g<16 && c.b>240);
            Debug.Log($"CHECK captured {name} {eye.name} magentaPixels={pink} position={eye.transform.position}");
            if(pink>w*h/100 && Environment.GetEnvironmentVariable("PRIVATE_ISOLATE")=="1")
            {
                if(name.StartsWith("Intro") && !introChecked) {introChecked=true;Isolate(eye,name);}
                if(name=="Creation" && !creatorChecked) {creatorChecked=true;Isolate(eye,name);}
            }
            if(pink>w*h/1000) Debug.LogWarning("CHECK unexpected magenta in "+name);
        }
        finally
        {
            foreach(var c in overlays) c.renderMode=RenderMode.ScreenSpaceOverlay;
            eye.targetTexture=target;eye.aspect=aspect;
            RenderTexture.active=prev; RenderTexture.ReleaseTemporary(rt);Object.Destroy(tex);
        }
    }
    public static void CheckRig()
    {
        foreach(var anim in Object.FindObjectsOfType<Animator>(true).Where(x=>x.avatar && x.avatar.name=="AvatarFBXAvatar").OrderByDescending(x=>x.isActiveAndEnabled).Take(14))
        {
            Debug.Log($"RIG {PathOf(anim.transform)} active={anim.isActiveAndEnabled} valid={anim.avatar.isValid} human={anim.isHuman} ctrl={anim.runtimeAnimatorController} init={anim.isInitialized} speed={anim.speed} cull={anim.cullingMode}");
            if(!anim.isInitialized || !anim.isHuman) continue;
            var arm=anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var leg=anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Debug.Log($"POSE {anim.name} arm={arm?.localEulerAngles} leg={leg?.localEulerAngles} state={anim.GetCurrentAnimatorStateInfo(0).normalizedTime} clips="+string.Join(",",anim.GetCurrentAnimatorClipInfo(0).Select(c=>c.clip.name+" human="+c.clip.humanMotion+" weight="+c.weight)));
        }
        Debug.Log("NAV count "+Object.FindObjectsOfType<UnityEngine.AI.NavMeshAgent>().Count(x=>x.enabled && x.isOnNavMesh));
    }
    static void InspectScene()
    {
        foreach(var camera in Object.FindObjectsOfType<Camera>())
            Debug.Log($"SURVEY camera {camera.name} {camera.depth} {camera.cullingMask} {camera.targetTexture}");
        foreach(var mat in Resources.FindObjectsOfTypeAll<Material>().Where(m=>m && (!m.shader || !m.shader.isSupported || System.Text.RegularExpressions.Regex.IsMatch(m.name,"water|avatar|liquid|ocean|sea |skin",System.Text.RegularExpressions.RegexOptions.IgnoreCase))).GroupBy(m=>m.name).Select(g=>g.First()))
            Debug.Log($"SURVEY mat {mat.name} shader={mat.shader} supported={mat.shader && mat.shader.isSupported} color={(mat.HasProperty("_BaseColor")?mat.GetColor("_BaseColor"):Color.clear)}");
        foreach(var render in Object.FindObjectsOfType<Renderer>().Where(r=>r.bounds.size.magnitude>300 || r.name=="Body" || r.name=="Water").Take(120))
            Debug.Log($"SURVEY renderer {render.name} {render.bounds} {string.Join(",",render.sharedMaterials.Select(m=>m?m.name+"/"+m.shader.name:"missing"))}");
        foreach(var img in Object.FindObjectsOfType<Image>(true).Where(i=>i.sprite && i.sprite.name.ToLower().Contains("logo")))
            Debug.Log($"SURVEY logo {img.name} {img.sprite.name} {img.gameObject.activeInHierarchy} {img.rectTransform.rect}");
    }

    static double started, next, report;
    static int step;
    static GameObject rainProbe;
    static bool oldEnabled;
    static EnterPlayModeOptions oldOptions;
    static int loadedFrame = -1;
    static bool saveRequested, rackDone;
    static readonly bool Rack=Environment.GetEnvironmentVariable("PRIVATE_RACK")=="1";
    static double introStarted;
    static int gameplayFrame = -1;
    static bool Tutorial => Environment.GetEnvironmentVariable("PRIVATE_TUTORIAL")=="1";
    static bool Resume => File.Exists("/root/.config/unity3d/TVGS/.resume");
    static NewGameTest()
    {
        if(SessionState.GetBool(Key,false)) EditorApplication.update+=Tick;
    }
#if UNITY_EDITOR_LINUX
    // Unity skips GDK setup with -nographics. Input System still queries X11
    // for keyboard prompt names, even on a touch-only test under xvfb-run.
    [System.Runtime.InteropServices.DllImport("libgdk-3.so.0")]
    static extern int gdk_init_check(IntPtr argc,IntPtr argv);
#endif
    public static void Run()
    {
        if(!Application.isBatchMode || Environment.GetEnvironmentVariable("PRIVATE_NEW_GAME")!="1" ||
           !File.Exists("/root/.config/unity3d/TVGS/.isolated") ||
           Directory.Exists("/root/.config/unity3d/TVGS/Schedule I/Saves") != Resume)
            throw new InvalidOperationException("Needs a fresh test mount");
#if UNITY_EDITOR_LINUX
        if(Headless && gdk_init_check(IntPtr.Zero,IntPtr.Zero)==0)
            throw new InvalidOperationException("Run the null-graphics test under xvfb-run");
#endif
        DeviceMasks.Restore();
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity");
        // Software rendering duplicates the world in host RAM. This affects only
        // the isolated Linux test player. Priority RV and bungalow maps opt out.
        QualitySettings.globalTextureMipmapLimit=2;
        oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static string PathOf(Transform t) => t.parent ? PathOf(t.parent)+"/"+t.name : t.name;
    static Button Find(string method,string screen)
    {
        return Object.FindObjectsOfType<Button>().Where(b=>PathOf(b.transform).Contains("/"+screen+"/") &&
            Enumerable.Range(0,b.onClick.GetPersistentEventCount()).Any(i=>b.onClick.GetPersistentMethodName(i)==method))
            .OrderBy(b=>PathOf(b.transform),StringComparer.Ordinal).FirstOrDefault();
    }
    static UnityEngine.InputSystem.Touchscreen menuScreen;
    static Vector2 menuPos;
    static int menuFrame,menuClicks,quickStart;
    static readonly bool QuickTap=Environment.GetEnvironmentVariable("PRIVATE_QUICK_TAP")=="1";
    static void MenuContact(UnityEngine.InputSystem.TouchPhase phase)
    {
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(menuScreen,new UnityEngine.InputSystem.LowLevel.TouchState{touchId=9,position=menuPos,phase=phase});
    }
    static void Press(Button b)
    {
        if(!b || !b.gameObject.activeInHierarchy || !b.interactable) throw new Exception("Unavailable button at step "+step);
        Debug.Log("FLOW press "+PathOf(b.transform));
        if(step==0 && ((Resume && !Headless) || QuickTap))
        {
            UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            menuScreen=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            var c=b.GetComponentInParent<Canvas>();
            var r=(RectTransform)b.transform;
            menuPos=RectTransformUtility.WorldToScreenPoint(c.renderMode==RenderMode.ScreenSpaceOverlay?null:c.worldCamera,r.TransformPoint(r.rect.center));
            Debug.Log("MENU touch "+b.name+" "+menuPos);
            menuFrame=Time.frameCount;
            MenuContact(UnityEngine.InputSystem.TouchPhase.Began);
            if(QuickTap)
            {
                quickStart=Time.frameCount;
                b.onClick.AddListener(()=>menuClicks++);
                MenuContact(UnityEngine.InputSystem.TouchPhase.Ended);
                menuFrame=0;
            }
            return;
        }
        b.onClick.Invoke();
    }
    static void Finish(int code)
    {
        Debug.Log("FLOW exit "+code);
        EditorApplication.update-=Tick;
        SessionState.SetBool(Key,false);
        EditorSettings.enterPlayModeOptions = oldOptions;
        EditorSettings.enterPlayModeOptionsEnabled = oldEnabled;
        foreach(var pad in Object.FindObjectsOfType<WorldTouchPad>())
            pad.SendMessage("OnApplicationQuit",SendMessageOptions.DontRequireReceiver);
        // The editor tears down the coroutine service before the preview eyes.
        // Let the menu avatar stop its blink routines while the service exists.
        var rig=Object.FindObjectOfType<ScheduleOne.UI.MainMenu.MainMenuRig>();
        if(rig && rig.Avatar) rig.Avatar.gameObject.SetActive(false);
        EditorApplication.Exit(code);
    }
    static void CapturePlayerView(string name)
    {
        if(Headless) return;
        var camera=Camera.main;
        var hdr=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var resolved=RenderTexture.GetTemporary(960,540,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var old=camera.targetTexture;
        var prior=RenderTexture.active;
        var img=new Texture2D(960,540,TextureFormat.RGB24,false);
        try {
            Debug.Log($"STORY view {name} eye={camera.transform.position} forward={camera.transform.forward}");
            camera.targetTexture=hdr;
            camera.Render();
            Graphics.Blit(hdr,resolved);
            RenderTexture.active=resolved;
            img.ReadPixels(new Rect(0,0,960,540),0,0);
            img.Apply();
            File.WriteAllBytes("/root/.config/unity3d/TVGS/"+name+".png",img.EncodeToPNG());
        } finally {
            camera.targetTexture=old;
            RenderTexture.active=prior;
            RenderTexture.ReleaseTemporary(resolved);
            RenderTexture.ReleaseTemporary(hdr);
            Object.DestroyImmediate(img);
        }
    }

    // Visual inspection only. Never move the player or write the probe camera to a save.
    static void InspectHill()
    {
        var eye=Camera.main.transform;
        var pos=eye.position;
        var rotation=eye.rotation;
        try {
            eye.SetPositionAndRotation(pos+Vector3.up*25,Quaternion.Euler(22,0,0));
            CapturePlayerView("hill");
            eye.SetPositionAndRotation(pos+Vector3.up*10,Quaternion.Euler(13,145,0));
            CapturePlayerView("ridge");
        } finally { eye.SetPositionAndRotation(pos,rotation); }
    }

    static void CheckGraphics(Camera player, RenderTexture rt, Texture2D image)
    {
        var sky=RenderSettings.skybox;
        if(rainProbe)
        {
            var particles=rainProbe.GetComponentInChildren<ParticleSystem>();
            Debug.Log("CHECK rain live particles "+(particles ? particles.particleCount : -1));
            rainProbe.SetActive(false);
            Object.Destroy(rainProbe);
        }
        var agents=Object.FindObjectsOfType<UnityEngine.AI.NavMeshAgent>();
        Debug.Log($"CHECK agents {agents.Length} active={agents.Count(t=>t.enabled)} bound={agents.Count(t=>t.enabled && t.isOnNavMesh)}");
        int routed=0;
        var path=new UnityEngine.AI.NavMeshPath();
        foreach(var agent in agents.Where(t=>t.enabled && t.isOnNavMesh))
        {
            var filter=new UnityEngine.AI.NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
            foreach(var dir in new[]{Vector3.right,Vector3.forward,Vector3.left,Vector3.back})
                if(UnityEngine.AI.NavMesh.SamplePosition(agent.nextPosition+dir*2,out var hit,1,filter)
                   && agent.CalculatePath(hit.position,path) && path.status==UnityEngine.AI.NavMeshPathStatus.PathComplete)
                { routed++; break; }
        }
        Debug.Log("CHECK complete routes "+routed);
        foreach(var agent in agents.Where(t=>t.enabled && !t.isOnNavMesh))
            Debug.Log($"CHECK lost {PathOf(agent.transform)} type={agent.agentTypeID} pos={agent.transform.position}");
        Vector3 home=new Vector3(16.86f,2.82f,-83.9f);
        foreach(var lamp in Resources.FindObjectsOfTypeAll<Light>().Where(t=>t.gameObject.scene.IsValid() && Vector3.Distance(t.transform.position,home)<9))
            Debug.Log($"CHECK lamp {PathOf(lamp.transform)} pos={lamp.transform.position} color={lamp.color} on={lamp.isActiveAndEnabled} kind={lamp.type} intensity={lamp.intensity} range={lamp.range} mask={lamp.cullingMask} bake={lamp.lightmapBakeType}");
        foreach(var mesh in Object.FindObjectsOfType<MeshRenderer>().Where(t=>t.enabled && Vector3.Distance(t.bounds.center,home)<7))
        foreach(var mat in mesh.sharedMaterials.Where(m=>m && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent>0))
            Debug.Log($"CHECK glow {PathOf(mesh.transform)} {mesh.bounds.center} {mat.name} {mat.GetColor("_EmissionColor")} keyword={mat.IsKeywordEnabled("_EMISSION")}");
        foreach(var vfx in Resources.FindObjectsOfTypeAll<UnityEngine.VFX.VisualEffect>().Where(t=>t.gameObject.scene.IsValid() && t.visualEffectAsset).GroupBy(t=>t.visualEffectAsset.name))
            Debug.Log($"CHECK vfx {vfx.Key} {vfx.Count()} {PathOf(vfx.First().transform)} active={vfx.Count(c=>c.isActiveAndEnabled)}");
        foreach(var fog in Object.FindObjectsOfType<VolumetricFogAndMist2.VolumetricFog>())
            Debug.Log($"CHECK fog {PathOf(fog.transform)} {fog.transform.position} size={fog.transform.lossyScale} enabled={fog.enabled}");
        Debug.Log($"GRAPHICS light={RenderSettings.sun} fog={RenderSettings.fog} shadows={QualitySettings.shadows} urpDistance={UniversalRenderPipeline.asset.shadowDistance} sunShadows={RenderSettings.sun?.shadows}");
        Debug.Log($"GRAPHICS sky={(sky ? sky.shader.name : "none")} supported={(sky && sky.shader.isSupported)} upper={Shader.GetGlobalColor("_SkyUpperColor")} lower={Shader.GetGlobalColor("_SkyLowerColor")} sun={Shader.GetGlobalVector("_SunDirection")}");
        var nearby = Object.FindObjectsOfType<MeshRenderer>().Where(r=>r.enabled &&
            (r.bounds.center-player.transform.position).sqrMagnitude<25).SelectMany(r=>r.sharedMaterials)
            .Where(m=>m).Distinct().ToArray();
        foreach(var m in nearby)
            Debug.Log($"GRAPHICS local {m.name} shader={m.shader.name} texture={(m.mainTexture ? m.mainTexture.name : "none")}");
        // URP adopts the capture target format even when allowHDR is true.
        // Keep scene radiance until post-processing, then resolve into the sRGB readback.
        var hdr=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var view = new GameObject("Exterior check").AddComponent<Camera>();
        try
        {
            view.enabled=false;
            view.farClipPlane=650;
            view.clearFlags=CameraClearFlags.Skybox;
            var data=view.GetUniversalAdditionalCameraData();
            data.SetRenderer(2);
            WorldForwardCamera.Configure(view);
            data.renderShadows=true;
            view.targetTexture=hdr;
            void Shot(string name,Vector3 position,Quaternion rotation)
            {
                view.transform.SetPositionAndRotation(position,rotation);
                Object.FindObjectOfType<WorldForwardCamera>().DrawMist(view,Color.Lerp(Shader.GetGlobalColor("_SkyLowerColor"),Shader.GetGlobalColor("_SkyMiddleColor"),.39f));
                view.Render();
                Graphics.Blit(hdr,rt);
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,960,540),0,0);
                image.Apply();
                var pixels=image.GetPixels32();
                int magenta=pixels.Count(p=>p.r>245 && p.g<10 && p.b>245);
                Debug.Log($"GRAPHICS {name} magenta={magenta} visible={pixels.Any(p=>p.g>32)}");
                File.WriteAllBytes("/root/.config/unity3d/TVGS/"+name+".png",image.EncodeToPNG());
            }
            if(Environment.GetEnvironmentVariable("PRIVATE_RV_ONLY")!="1")
            {
                Shot("exterior",new Vector3(12,13,-95),Quaternion.Euler(7,15,0));
                data.renderShadows=false;
                Shot("unshadowed",new Vector3(12,13,-95),Quaternion.Euler(7,15,0));
                data.renderShadows=true;
                Shot("grove",new Vector3(10,6,-96),Quaternion.Euler(6,21,0));
                view.transform.SetPositionAndRotation(new Vector3(12,13,-95),Quaternion.Euler(7,15,0));
                var top=view.ViewportPointToRay(new Vector3(.5f,.92f,0));
                foreach(var r in Object.FindObjectsOfType<MeshRenderer>().Where(r=>r.enabled && r.bounds.IntersectRay(top)).OrderBy(r=>r.bounds.SqrDistance(top.origin)).Take(14))
                    Debug.Log($"GRAPHICS overhead {PathOf(r.transform)} {r.bounds} layer={r.gameObject.layer}");
                view.cullingMask=player.cullingMask;
                Shot("town",new Vector3(7,38,-115),Quaternion.Euler(13,0,0));
                view.cullingMask=0;
                Shot("sky",new Vector3(12,13,-95),Quaternion.Euler(7,15,0));
                view.cullingMask=player.cullingMask;
            }
            view.fieldOfView=80;
            Shot("interior",new Vector3(16.86f,2.82f,-83.9f),Quaternion.Euler(0,-90,0));
            Shot("aisle",new Vector3(16.55f,2.88f,-84.11f),Quaternion.Euler(1,-90,0));
            Shot("rack",new Vector3(14.55f,2.52f,-83.9f),Quaternion.Euler(12,-119,0));
            var quests=Object.FindObjectsOfType<ScheduleOne.Quests.Quest>(true);
            var npcs=Object.FindObjectsOfType<ScheduleOne.NPCs.NPC>(true);
            Debug.Log($"STORY quests={quests.Length} NPCs={npcs.Length} Stan={npcs.Count(n=>n.HasNPCData && n.ID=="stan_carney")}");
            foreach(var quest in quests.Where(m=>m.State.ToString()=="Active"))
                Debug.Log($"STORY active {quest.Title}");
            foreach(var b in Object.FindObjectsOfType<ScheduleOne.Property.Business>(true))
                Debug.Log($"STORY business {b.PropertyCode} owned={b.IsOwned}");
            foreach(var r in Object.FindObjectsOfType<MeshRenderer>().Where(r=>(r.bounds.center-view.transform.position).sqrMagnitude<16))
                if(r.sharedMaterial && (r.sharedMaterial.name.StartsWith("metal_") || r.sharedMaterial.name.StartsWith("mansion_")))
                    Debug.Log($"RACK {r.name} {r.bounds.center} {r.sharedMaterial.name} {r.sharedMaterial.mainTexture}");
            Shot("counter",new Vector3(16.1f,2.76f,-83.93f),Quaternion.Euler(25,-119,0));
            var sun=RenderSettings.sun;
            if(sun)
            {
                var oldSun=sun.transform.rotation;
                try
                {
                    sun.transform.forward=new Vector3(-.31f,-.21f,.93f).normalized;
                    Shot("side-sun",new Vector3(16.86f,2.82f,-83.9f),Quaternion.Euler(0,-90,0));
                }
                finally { sun.transform.rotation=oldSun; }
            }
        }
        finally { view.targetTexture=null; RenderTexture.ReleaseTemporary(hdr); Object.DestroyImmediate(view.gameObject); }
    }
    static string Role=>Environment.GetEnvironmentVariable("PRIVATE_LAN_TEST");
    static string Shared=>Environment.GetEnvironmentVariable("PRIVATE_LAN_SYNC");
    static int sequence;
    static Vector3 origin;
    static bool moved,crouched,standing;
    static void LanTick(double now)
    {
        var host=Role=="host";
        var lan=LanSession.Current;
        if(!lan) return;
        if(now-started>5400 || !string.IsNullOrEmpty(lan.Error)) {Debug.LogError("LAN TEST "+lan.Error);Finish(3);return;}
        if(step==0 && DeviceMenu.Home && DeviceDashboard.Verified)
        {
            if(host)
            {
                lan.Host();
                Press(GameObject.Find("MainMenu/Home/Bank/Panel/Continue").GetComponent<Button>());
                step=1; next=now+2;
            }
            else if(File.Exists(Shared+"/ready"))
            {
                lan.Join(Environment.GetEnvironmentVariable("PRIVATE_LAN_IP"),File.ReadAllText(Shared+"/ready"));
                step=4;
            }
            return;
        }
        if(step==1 && now>=next) {Press(Find("LoadGame","Continue"));step=4;return;}
        if(step!=4 || !LanSession.Ready) return;
        if(host && !File.Exists(Shared+"/ready")) File.WriteAllText(Shared+"/ready",lan.Code);
        var local=ScheduleOne.PlayerScripts.Player.Local;
        var remote=Object.FindObjectsOfType<ScheduleOne.PlayerScripts.Player>().FirstOrDefault(p=>p!=local && !p.IsOwner && !string.IsNullOrEmpty(p.PlayerCode) && p.PlayerCode!="0");
        if(!remote || !local || !remote.Avatar || !remote.Avatar.Animation || !local.PlayerLoaded) return;
        var marker=Shared+"/"+Role;
        if(!File.Exists(marker)) File.WriteAllText(marker,local.PlayerCode);
        var other=Shared+"/"+(host?"guest":"host");
        if(!File.Exists(other) || remote.PlayerCode!=File.ReadAllText(other) || remote.PlayerCode==local.PlayerCode) return;
        var move=Object.FindObjectOfType<ScheduleOne.PlayerScripts.PlayerMovement>();
        if(!move || !move.Controller.enabled) return;
        if(sequence==0)
        {
            origin=remote.transform.position;
            Debug.Log("LAN TEST distinct peer IDs and local player loaded "+Role);
            next=now+5;sequence++;
        }
        var delta=remote.transform.position-origin;delta.y=0;
        moved|=delta.magnitude>.4f;
        crouched|=remote.Avatar.Animation.IsCrouched;
        standing|=crouched && !remote.Avatar.Animation.IsCrouched;
        if(now<next) return;
        Debug.Log($"LAN TEST {Role} phase={sequence} remoteXZ={delta.magnitude:F2} remoteCrouch={remote.Crouched} animation={remote.Avatar.Animation.IsCrouched}");
        if(moved && standing && !File.Exists(marker+".pass")) File.WriteAllText(marker+".pass","ok");
        if(File.Exists(other+".pass") && File.Exists(marker+".pass"))
        {
            Debug.Log("LAN TEST PASS "+Role);
            Finish(0);return;
        }
        if(sequence>30) {Finish(4);return;}
        move.SetCrouched(sequence%2==1);
        // Headless frames can take seconds. Drive the local collision
        // controller directly so the test impulse cannot expire between frames.
        var before=move.Controller.transform.position;
        move.Controller.Move((sequence%2==1?1:-1)*Vector3.right*1.25f);
        Debug.Log($"LAN TEST {Role} local step={Vector3.Distance(before,move.Controller.transform.position):F2}");
        sequence++;next=now+4;
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying || EditorApplication.isCompiling || Time.frameCount<2) return;
        try
        {
            EditorApplication.QueuePlayerLoopUpdate();
            if(menuFrame>0 && Time.frameCount>=menuFrame+3)
            {
                menuFrame=0;
                MenuContact(UnityEngine.InputSystem.TouchPhase.Ended);
            }
            // The input system queues mouse events for the next dynamic update.
            if(QuickTap && quickStart>0 && Time.frameCount-quickStart<8) return;
            double now=EditorApplication.timeSinceStartup;
            if(started==0){started=now;next=now+4;}
            if(Role=="host" || Role=="guest"){LanTick(now);return;}
            string scene=SceneManager.GetActiveScene().name;
            if (Rack && gameplayFrame>=0 && step==4 && !rackDone)
            {
                rackDone=RackProbe.Tick(Camera.main);
                return;
            }
            if (!Rack && gameplayFrame>=0 && step==4 && !TouchProbe.Complete)
            {
                if(now-started>1800){Finish(3);return;}
                TouchProbe.Tick(Camera.main);
                return;
            }
            if (step==5)
            {
                if(scene=="Menu" && GameObject.Find("MainMenu/Home/Bank/Panel/Continue"))
                {
                    Debug.Log("FLOW returned to Menu");
                    // Release the selected gamepad panels while their animation service is alive.
                    foreach(var menu in Object.FindObjectsOfType<ScheduleOne.UIScreen>())
                        if(menu && menu.CurrentSelectedPanel) menu.RemovePanel(menu.CurrentSelectedPanel);
                    Finish(0);
                }
                else if(now>next) Finish(6);
                return;
            }
            if(!loadShot && !Resume && step==4 && scene=="Menu")
            {
                var screen=Object.FindObjectOfType<ScheduleOne.UI.LoadingScreen>();
                if(screen && screen.IsOpen && screen.BackgroundImage1.sprite && screen.BackgroundImage1.color.a>.75f)
                {
                    loadShot=true; ScreenCheck("Loading");
                }
            }
            if(now>=report)
            {
                report=now+8;
                var load=Object.FindObjectOfType<ScheduleOne.Persistence.LoadManager>();
                Debug.Log($"FLOW stage={step} scene={scene} frame={Time.frameCount} status={(load?load.LoadStatus.ToString():"none")} camera={Camera.main} active={Object.FindObjectsOfType<Renderer>().Length}");
                if(step>=4 && scene!="Menu" && load && load.IsGameLoaded && Camera.main)
                {
                    if(Tutorial)
                    {
                        if(scene!="Tutorial") throw new Exception("Unexpected tutorial scene "+scene);
                        if(loadedFrame < 0) loadedFrame=Time.frameCount;
                        if(Time.frameCount-loadedFrame<60) return;
                        var entries=Object.FindObjectsOfType<ScheduleOne.Quests.QuestEntry>(true);
                        if(!entries.Any(e=>e.State.ToString()=="Active"))
                        {
                            if(Time.frameCount-loadedFrame>1800 || now-started>900) throw new Exception("Tutorial objective did not activate");
                            return;
                        }
                        Debug.Log($"STORY Tutorial quest entries={entries.Length}");
                        foreach(var entry in entries.Where(e=>e.State.ToString()=="Active"))
                            Debug.Log("STORY Tutorial objective "+entry.Title);
                        if(entries.Length==0) throw new Exception("No tutorial quest entries");
                        var seed="/root/.config/unity3d/TVGS/defaults";
                        Directory.CreateDirectory(Path.Combine(seed,"Player_0"));
                        ScheduleOne.PlayerScripts.Player.Local.WriteData(seed);
                        var generic=Object.FindObjectOfType<ScheduleOne.Persistence.GenericSaveablesManager>();
                        if(generic) File.WriteAllText(Path.Combine(seed,"GenericSaveables.json"),generic.GetSaveString());
                        Debug.Log("STORY tutorial registered="+(ScheduleOne.Quests.Quest.GetQuest("Another Day in Paradise")!=null));
                        var storage=Object.FindObjectOfType<ScheduleOne.Persistence.SaveManager>();
                        var slot=load.LoadedGameFolderPath;
                        if(Resume && Headless && Environment.GetEnvironmentVariable("PRIVATE_LOAD_ONLY")=="1")
                        {
                            if(!ScheduleOne.PlayerScripts.Player.Local.PlayerLoaded || WorldLoading.Active)
                                throw new Exception("Premature player or graphics readiness");
                            Debug.Log("FLOW existing tutorial save ready");
                            step=5;
                            next=EditorApplication.timeSinceStartup+180;
                            load.ExitToMenu();
                            return;
                        }
                        if(Resume && !(Rack?rackDone:TouchProbe.Complete)) { gameplayFrame=Time.frameCount;return; }
                        if(!slot.EndsWith("/TutorialProgress")) throw new Exception("Unsafe tutorial destination "+slot);
                        if(!saveRequested)
                        {
                            storage.Save();
                            saveRequested=true;
                            Debug.Log("SURVEY saving "+slot);
                            return;
                        }
                        if(storage.IsSaving) return;
                        if(!File.Exists(Path.Combine(slot,"Players/Player_0/Player.json")) ||
                           !File.Exists(Path.Combine(slot,"Quests.json")) || ScheduleOne.Persistence.SaveManager.SaveError) throw new Exception("Incomplete tutorial save "+slot);
                        Debug.Log("SURVEY checkpoint persisted "+slot);
                        InspectScene();
                        CapturePlayerView("tutorial");
                        InspectHill();
                        step=5;
                        next=EditorApplication.timeSinceStartup+180;
                        load.ExitToMenu();
                        return;
                    }
                    if(loadedFrame < 0)
                    {
                        loadedFrame = Time.frameCount;
                        introStarted = now;
                        Debug.Log("FLOW loaded, waiting for intro and character creator");
                    }
                    else if (gameplayFrame < 0)
                    {
                        var creator = Object.FindObjectOfType<ScheduleOne.CharacterCreator.CharacterCreator>();
                        var intro = Object.FindObjectOfType<ScheduleOne.Cutscenes.IntroManager>();
                        if (creator && creator.IsOpen)
                        {
                            Debug.Log("FLOW completing character creator with its current settings");
                            ScreenCheck("Creation");
                            creator.Done();
                        }
                        else if ((intro && intro.IsPlaying) || PathOf(Camera.main.transform).Contains("/@Intro/"))
                        {
                            if(introShots<12 && Time.time>=nextIntroShot)
                            {
                                ScreenCheck("Intro"+introShots++);
                                nextIntroShot=Time.time+4;
                            }
                            Debug.Log($"FLOW intro still active, game time={Time.time} scale={Time.timeScale}");
                            if(now-introStarted>780) {Finish(5);return;}
                        }
                        else if (Time.frameCount - loadedFrame >= 60)
                        {
                            CapturePlayerView("arrival");
                            gameplayFrame = Time.frameCount;
                        }
                    }
                    else if (!saveRequested)
                    {
                        var manager=Object.FindObjectOfType<ScheduleOne.Persistence.SaveManager>();
                        if(!manager || !Application.persistentDataPath.StartsWith("/root/.config/unity3d/TVGS/"))
                            throw new InvalidOperationException("No isolated save manager");
                        Debug.Log("FLOW saving test slot");
                        manager.Save();
                        if(Headless) { saveRequested=true; return; }
                        rainProbe=new GameObject("Rain test");
                        var effect=rainProbe.AddComponent<UnityEngine.VFX.VisualEffect>();
                        effect.visualEffectAsset=AssetDatabase.LoadAssetAtPath<UnityEngine.VFX.VisualEffectAsset>("Assets/VisualEffectAsset/Rain.asset");
                        effect.SetFloat("RainStrength",.65f);
                        rainProbe.AddComponent<DeviceEffects>();
                        effect.Play();
                        saveRequested=true;
                    }
                    else if(Time.frameCount - gameplayFrame >= 60 && !Object.FindObjectOfType<ScheduleOne.Persistence.SaveManager>().IsSaving)
                    {
                        if(Headless)
                        {
                            CheckRig();
                            Debug.Log("FLOW null graphics, skipping image checks");
                            step=5;
                            next=EditorApplication.timeSinceStartup+180;
                            load.ExitToMenu();
                            return;
                        }
                        var camera=Camera.main;
                        Debug.Log($"FLOW active camera={PathOf(camera.transform)} position={camera.transform.position} forward={camera.transform.forward} mask={camera.cullingMask} fov={camera.fieldOfView}");
                        bool black=false;
                        var previous=camera.targetTexture;
                        var active=RenderTexture.active;
                        var rt=RenderTexture.GetTemporary(960,540,24);
                        var image=new Texture2D(960,540,TextureFormat.RGB24,false);
                        try
                        {
                            camera.targetTexture=rt;
                            camera.Render();
                            RenderTexture.active=rt;
                            image.ReadPixels(new Rect(0,0,960,540),0,0);
                            image.Apply();
                            File.WriteAllBytes("/root/.config/unity3d/TVGS/camera.png",image.EncodeToPNG());
                            var playerVisible=image.GetPixels32().Any(px=>px.r>15 || px.g>15 || px.b>15);
                            if(playerVisible) CheckGraphics(camera,rt,image);
                            if(!playerVisible)
                            {
                                black=true;
                                Debug.LogWarning("FLOW black camera, checking same pose without camera effects");
                                var probe=new GameObject("Diagnostic camera").AddComponent<Camera>();
                                try
                                {
                                    probe.enabled=false;
                                    probe.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);
                                    probe.fieldOfView=camera.fieldOfView;
                                    probe.nearClipPlane=camera.nearClipPlane;
                                    probe.farClipPlane=camera.farClipPlane;
                                    probe.cullingMask=camera.cullingMask;
                                    var data=probe.GetUniversalAdditionalCameraData();
                                    data.SetRenderer(2); // Forward Renderer on all four recovered quality profiles
                                    data.renderPostProcessing=false;
                                    data.renderShadows=false;
                                    probe.targetTexture=rt;
                                    probe.Render();
                                    RenderTexture.active=rt;
                                    image.ReadPixels(new Rect(0,0,960,540),0,0);
                                    image.Apply();
                                    File.WriteAllBytes("/root/.config/unity3d/TVGS/forward.png",image.EncodeToPNG());
                                    Debug.Log("FLOW forward-visible="+image.GetPixels32().Any(px=>px.r>15 || px.g>15 || px.b>15));
                                }
                                finally { Object.DestroyImmediate(probe.gameObject); }
                            }
                        }
                        finally
                        {
                            camera.targetTexture=previous;
                            RenderTexture.active=active;
                            RenderTexture.ReleaseTemporary(rt);
                            Object.DestroyImmediate(image);
                        }
                        if(black) { Finish(4); return; }
                        Debug.Log("FLOW returning to Menu");
                        step=5;
                        next=EditorApplication.timeSinceStartup+180;
                        load.ExitToMenu();
                        return;
                    }
                }
            }
            if(now-started>1800 || (scene=="Menu" && now-started>600 && step<4)){Finish(3);return;}
            if(now<next || scene!="Menu")return;
            next=now+2;
            if(QuickTap && step==1)
            {
                Debug.Log("MENU same-frame tap clicks="+menuClicks);
                Finish(menuClicks==1 ? 0 : 2);
                return;
            }
            if(step==0 && (!DeviceDashboard.Verified || !DeviceMenu.Home)) return;
            if(step==0 && QuickTap)
            {
                var gear=typeof(DeviceSettings).GetProperty("Gear",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                if(DeviceMenu.WaitingForMenu || !(bool)gear.GetValue(null) || !Object.FindObjectOfType<DeviceDashboard>().isActiveAndEnabled)
                    throw new Exception("Home dashboard or settings gear unavailable");
                Debug.Log("MENU changelog, battery dashboard and gear ready");
            }
            if(step==0){DeviceSettings.CheckDisplay();CheckRig();if(!Headless) InspectScene();if(!Resume && !QuickTap) ScreenCheck("Home");}
            if (Resume && step < 4)
            {
                if(step==0)
                {
                    Press(GameObject.Find("MainMenu/Home/Bank/Panel/Continue").GetComponent<Button>());
                    step=1;
                }
                else
                {
                    Press(Find("LoadGame","Continue"));
                    step=4;
                }
                return;
            }
            switch(step)
            {
                case 0: Press(GameObject.Find("MainMenu/Home/Bank/Panel/NewGame").GetComponent<Button>());break;
                case 1: Press(Find("SlotSelected","NewGameScreen"));break;
                case 2:
                    var setup=GameObject.Find("MainMenu/SetupScreen");
                    var input=setup.GetComponentInChildren<TMPro.TMP_InputField>();
                    input.text="Preview";
                    input.onEndEdit.Invoke(input.text);
                    var skip=setup.GetComponentInChildren<Toggle>();
                    if(skip && skip.interactable)skip.isOn=!Tutorial;
                    Debug.Log("FLOW setup skip="+(skip && skip.isOn));
                    break;
                case 3: Press(Find("StartGame","SetupScreen"));break;
                default:return;
            }
            step++;
        }
        catch(Exception ex){Debug.LogException(ex);Finish(2);}
    }
}
