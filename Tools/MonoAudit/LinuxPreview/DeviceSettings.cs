using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Profiling;
using System.IO;
using System;
using ScheduleOne.Persistence;

public sealed class DeviceSettings : MonoBehaviour
{
    static readonly int[] minutes={1,3,5,10};
    static readonly string[] intervals={"1 min","3 min","5 min","10 min"};
    const string Key="Device.Options.";
    public static bool Open {get;private set;}
    public static int Interval {get;private set;}=300;
    Texture2D gear;
    bool fps,stats;
    int index,frames;
    float sample;
    string summary="";
    static StreamWriter log;
    static readonly object gate=new object();
    static bool failed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        Application.logMessageReceivedThreaded-=Record;
#if UNITY_IOS && !UNITY_EDITOR
        // Some engine errors (notably failed coroutine continuations) have no C# stack.
        Application.SetStackTraceLogType(LogType.Error,StackTraceLogType.Full);
        Application.SetStackTraceLogType(LogType.Exception,StackTraceLogType.Full);
#endif
        HideWithController=PlayerPrefs.GetInt(Key+"hide")==1;
        HoldView=PlayerPrefs.GetInt(Key+"hold")==1;
        scaleIndex=Mathf.Clamp(PlayerPrefs.GetInt(Key+"scale",3),0,4);
        aspect=Mathf.Clamp(PlayerPrefs.GetInt("ResolutionIndex",0),0,3);
        cap=Mathf.Clamp(PlayerPrefs.GetInt("TargetFPS",60),15,120);
        PlayerPrefs.SetInt("ResolutionIndex",aspect);
        PlayerPrefs.SetInt("TargetFPS",cap);
        QualitySettings.streamingMipmapsMemoryBudget=256;
        Apply();
        Application.lowMemory+=LowMemory;
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged+=Scene;
        failed=false;
        try {
            log?.Dispose();
            var path=Path.Combine(Application.persistentDataPath,"Session.log");
            log=new StreamWriter(path,false){AutoFlush=true};
            log.WriteLine("Schedule I "+Application.version+" "+DateTime.UtcNow.ToString("O")+" "+SystemInfo.deviceModel);
            Application.logMessageReceivedThreaded+=Record;
        } catch(Exception) { failed=true; }
    }
    static void Record(string message,string trace,LogType kind)
    {
        lock(gate)
        {
            if(failed || log==null) return;
            try {
                log.WriteLine("{0:HH:mm:ss.fff} {1} {2}",DateTime.UtcNow,kind,message);
                if(kind==LogType.Error || kind==LogType.Exception || kind==LogType.Assert) log.WriteLine(trace);
            } catch(Exception) {failed=true;}
        }
    }
    void OnDestroy()
    {
        Application.logMessageReceivedThreaded-=Record;
        Application.lowMemory-=LowMemory;
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged-=Scene;
        lock(gate){ log?.Dispose();log=null; }
        Open=false;
    }
    void Awake()
    {
        gear=Resources.Load<Texture2D>("DeviceUI/gear_icon");
        fps=PlayerPrefs.GetInt(Key+"fps")==1;
        stats=PlayerPrefs.GetInt(Key+"stats")==1;
        index=Mathf.Clamp(PlayerPrefs.GetInt(Key+"interval",2),0,3);
        Interval=minutes[index]*60;
        sample=Time.unscaledTime;
    }
    void Store()
    {
        PlayerPrefs.SetInt(Key+"fps",fps?1:0);
        PlayerPrefs.SetInt(Key+"stats",stats?1:0);
        PlayerPrefs.SetInt(Key+"interval",index);
        PlayerPrefs.SetInt(Key+"hide",HideWithController?1:0);
        PlayerPrefs.SetInt(Key+"hold",HoldView?1:0);
        PlayerPrefs.SetInt(Key+"scale",scaleIndex);
        PlayerPrefs.Save();
        Interval=minutes[index]*60;
        summary="";
    }
    void Update()
    {
        Refresh();
        if(!Gear) Open=false;
        if(!fps && !stats) return;
        ++frames;
        float t=Time.unscaledTime;
        if(t-sample<.5f) return;
        summary=fps?Mathf.RoundToInt(frames/(t-sample))+" FPS  ":"";
        if(stats) summary+=((t-sample)*1000/frames).ToString("F1")+" ms   Unity "+
            (Profiler.GetTotalAllocatedMemoryLong()>>20)+" MB   Reserved "+(Profiler.GetTotalReservedMemoryLong()>>20)+" MB";
        frames=0;sample=t;
    }
    public static bool HideWithController,HoldView;
    public static bool Paused => pause && pause.IsPaused;
    public static Rect Safe {get;private set;}
    static ScheduleOne.UI.PauseMenu pause;
    static ScheduleOne.UI.MainMenu.SettingsScreen native;
    static ScheduleOne.UI.Handover.HandoverScreen deal;
    static readonly float[] scales={.5f,.65f,.75f,.85f,1f};
    static readonly string[] quality={"50%","65%","75%","85%","100%"};
    static readonly string[] formats={"Full screen","Safe area","16:9","18:9"};
    static int scaleIndex,aspect,cap;
    float refresh;
    static bool discover=true;
    ScheduleOne.DevUtilities.Settings settings;
    Texture background;
    Color backdrop;
    static Rect Area(int i)
    {
        var full=new Rect(0,0,Screen.width,Screen.height);
        if(i==0) return full;
        var safe=Screen.safeArea.width>0?Screen.safeArea:full;
        if(i==1) return safe;
        float ratio=i==2?16f/9:2;
        float h=Mathf.Min(safe.height,safe.width/ratio);
        return new Rect(safe.center.x-h*ratio/2,safe.center.y-h/2,h*ratio,h);
    }
    static void Modes()
    {
        var list=new System.Collections.Generic.List<Resolution>();
        for(int i=0;i<4;i++)
        {
            var r=Area(i);
            var mode=Screen.currentResolution;
            mode.width=Mathf.RoundToInt(r.width);
            mode.height=Mathf.RoundToInt(r.height);
            list.Add(mode);
        }
        ScheduleOne.GameInput.DeviceModes=list;
    }
    static int width,height;
    static Rect notch;
    static void Apply()
    {
        width=Screen.width;height=Screen.height;notch=Screen.safeArea;
        Modes();
        var viewport=Area(aspect);
        Safe=aspect==0 && notch.width>0?notch:viewport;
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=cap;
        var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if(pipeline) pipeline.renderScale=scales[scaleIndex];
    }
#if UNITY_EDITOR
    public static void CheckDisplay()
    {
        int savedScale=scaleIndex,savedCap=cap,savedAspect=aspect;
        try
        {
            for(int i=0;i<scales.Length;i++)
            {
                scaleIndex=i;
                aspect=i%4;
                cap=i==0?15:i==4?120:30*i;
                Apply();
                var modes=ScheduleOne.DevUtilities.DisplaySettings.GetResolutions();
                var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                if(modes.Count!=4 || modes[aspect].width<=0 || modes[aspect].height<=0 ||
                    Application.targetFrameRate!=cap || !pipeline || !Mathf.Approximately(pipeline.renderScale,scales[i]))
                    throw new Exception("Display configuration failed at "+i);
            }
            Debug.Log("DISPLAY verified four viewports, five render scales and 15-120 FPS targets");
        }
        finally {scaleIndex=savedScale;cap=savedCap;aspect=savedAspect;Apply();}
    }
#endif
    static void LowMemory()
    {
        QualitySettings.streamingMipmapsMemoryBudget=128;
        if(cleanup==null || cleanup.isDone) cleanup=Resources.UnloadUnusedAssets();
        Debug.LogWarning("iOS low memory. Reduced mip budget to 128 MB.");
    }
    static AsyncOperation cleanup;
    static string lastScene;
    static void Scene(UnityEngine.SceneManagement.Scene old,UnityEngine.SceneManagement.Scene next)
    {
        Open=false;
        string previous=string.IsNullOrEmpty(old.name)?lastScene:old.name;
        lastScene=next.name;
        Debug.Log("Scene "+previous+" to "+next.name+" Unity allocated MB "+(Profiler.GetTotalAllocatedMemoryLong()>>20)+" reserved MB "+(Profiler.GetTotalReservedMemoryLong()>>20));
        discover=true;
        Shader.SetGlobalFloat("_DeviceMenuFill",next.name=="Menu"?.42f:0f);
        if(previous=="Tutorial" && (next.name=="Menu" || next.name=="Main") && (cleanup==null || cleanup.isDone))
            cleanup=Resources.UnloadUnusedAssets();
    }
    GameObject blocker;
    void LateUpdate()
    {
        if(Open && !blocker)
        {
            blocker=new GameObject("Device settings input",typeof(Canvas),typeof(GraphicRaycaster));
            blocker.transform.SetParent(transform,false);
            var canvas=blocker.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32766;
            var shield=new GameObject("Block touches",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            shield.rectTransform.SetParent(blocker.transform,false);
            shield.rectTransform.anchorMin=Vector2.zero;
            shield.rectTransform.anchorMax=Vector2.one;
            shield.rectTransform.offsetMin=shield.rectTransform.offsetMax=Vector2.zero;
            shield.color=new Color(0,0,0,.4f);
        }
        if(blocker && blocker.activeSelf!=Open) blocker.SetActive(Open);
        if(width!=Screen.width || height!=Screen.height || notch!=Screen.safeArea) Apply();
        var camera=Camera.main;
        if(camera && !camera.targetTexture && camera.pixelRect!=Area(aspect)) camera.pixelRect=Area(aspect);
    }
    void Refresh()
    {
        if(Time.unscaledTime<refresh) return;
        refresh=Time.unscaledTime+.35f;
        if(discover)
        {
            discover=false;
            lastScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Shader.SetGlobalFloat("_DeviceMenuFill",lastScene=="Menu"?.42f:0f);
            foreach(var fpsSlider in FindObjectsOfType<ScheduleOne.UI.Settings.TargetFPSSlider>(true))
            {
                var slider=fpsSlider.GetComponentInChildren<Slider>(true);
                if(!slider) continue;
                slider.minValue=15; slider.maxValue=120; slider.wholeNumbers=true;
                slider.SetValueWithoutNotify(cap);
            }
            if(!pause) pause=FindObjectOfType<ScheduleOne.UI.PauseMenu>(true);
            if(!native) native=FindObjectOfType<ScheduleOne.UI.MainMenu.SettingsScreen>(true);
            if(!deal) deal=FindObjectOfType<ScheduleOne.UI.Handover.HandoverScreen>(true);
            if(native && !background)
            {
                foreach(var img in native.GetComponentsInChildren<Image>(true))
                    if(img.name=="Background" && img.sprite && img.sprite.texture && img.rectTransform.rect.width>400)
                    {background=img.sprite.texture;backdrop=img.color;break;}
            }
            if(!settings) settings=FindObjectOfType<ScheduleOne.DevUtilities.Settings>();
        }
        var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if(pipeline && !Mathf.Approximately(pipeline.renderScale,scales[scaleIndex])) pipeline.renderScale=scales[scaleIndex];
        if(settings)
        {
            int target=Mathf.Clamp(settings.DisplaySettings.TargetFPS,15,120);
            int format=Mathf.Clamp(settings.DisplaySettings.ResolutionIndex,0,3);
            if(target!=cap || format!=aspect || Application.targetFrameRate!=cap || QualitySettings.vSyncCount!=0)
            {cap=target;aspect=format;Apply();}
        }
    }
    static bool NativeOpen=>native && native.IsOpen && native.gameObject.activeInHierarchy;
    static bool DealOpen=>deal && deal.IsOpen;
    static bool Gear=>(DeviceMenu.Home || Paused) && !NativeOpen && !DealOpen;
    static Rect GearRect=>new Rect(Screen.width*.5f-Screen.height*.05f,Screen.height-Screen.safeArea.yMax+4,Screen.height*.10f,Screen.height*.10f);
    static Rect CloseRect=>new Rect(Screen.safeArea.xMax-Screen.height*.12f,Screen.height-Screen.safeArea.yMax+4,Screen.height*.11f,Screen.height*.11f);
    public static bool Captures(Vector2 pos)
    {
        pos.y=Screen.height-pos.y;
        return Open || (Gear && GearRect.Contains(pos)) || ((NativeOpen || DealOpen) && CloseRect.Contains(pos));
    }
    GUIStyle button,label;
    void Display(int fpsTarget,int ratio)
    {
        cap=Mathf.Clamp(fpsTarget,15,120);
        aspect=ratio;
        if(!settings) settings=FindObjectOfType<ScheduleOne.DevUtilities.Settings>();
        if(settings)
        {
            settings.DisplaySettings.TargetFPS=settings.UnappliedDisplaySettings.TargetFPS=cap;
            settings.DisplaySettings.ResolutionIndex=settings.UnappliedDisplaySettings.ResolutionIndex=aspect;
        }
        PlayerPrefs.SetInt("TargetFPS",cap);
        PlayerPrefs.SetInt("ResolutionIndex",aspect);
        Apply();Store();
    }
    static readonly Color green=new Color(.49f,.87f,.39f);
    int Options(string name,string[] choices,int current,int y)
    {
        GUI.color=Color.white;
        GUI.Label(new Rect(-315,y,192,39),name,label);
        float w=426f/choices.Length;
        for(int i=0;i<choices.Length;i++)
        {
            GUI.color=i==current?green:Color.white;
            if(GUI.Button(new Rect(-117+w*i,y,w-4,38),choices[i],button)) current=i;
        }
        GUI.color=Color.white;
        return current;
    }
    void OnGUI()
    {
        if(!Gear && !NativeOpen && !DealOpen && summary.Length==0) return;
        if(button==null)
        {
            button=new GUIStyle(GUI.skin.button){fontStyle=FontStyle.Bold};
            label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
        }
        var matrix=GUI.matrix; var color=GUI.color;
        if(NativeOpen || DealOpen)
        {
            button.fontSize=Mathf.RoundToInt(Screen.height*.052f);
            if(GUI.Button(CloseRect,"X",button))
            {
                if(DealOpen) deal.Close();
                else native.Close();
            }
        }
        if(Gear && !Open)
        {
            GUI.color=new Color(1,1,1,.54f);
            if(GUI.Button(GearRect,GUIContent.none,GUIStyle.none)) Open=true;
            GUI.DrawTexture(GearRect,gear,ScaleMode.ScaleToFit,true);
            GUI.color=Color.white;
        }
        float scale=Mathf.Min(Screen.height/540f,Screen.safeArea.width/690f);
        GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.safeArea.center.x,0),Quaternion.identity,Vector3.one*scale);
        label.fontSize=14;
        if(summary.Length>0 && !Open) GUI.Label(new Rect(-245,Gear?62:4,490,24),summary,label);
        if(Gear && Open)
        {
            GUI.color=new Color(.035f,.04f,.04f,.98f);
            GUI.DrawTexture(new Rect(-335,20,670,500),Texture2D.whiteTexture);
            if(background){GUI.color=backdrop;GUI.DrawTexture(new Rect(-335,20,670,500),background);}
            GUI.color=green;label.fontSize=25;
            GUI.Label(new Rect(-265,29,530,43),"DEVICE SETTINGS",label);
            GUI.DrawTexture(new Rect(-307,76,613,2),Texture2D.whiteTexture);
            GUI.color=Color.white;button.fontSize=17;label.fontSize=16;
            if(GUI.Button(new Rect(275,28,44,41),"X",button)) Open=false;
            if(GUI.Button(new Rect(-307,90,298,40),fps?"FPS counter   ON":"FPS counter   OFF",button)){fps=!fps;Store();}
            if(GUI.Button(new Rect(4,90,302,40),stats?"Frame time & memory   ON":"Frame time & memory   OFF",button)){stats=!stats;Store();}
            int a=Options("Autosave",intervals,index,141);
            int b=Options("Render scale",quality,scaleIndex,190);
            int c=Options("Screen fit",formats,aspect,239);
            if(a!=index || b!=scaleIndex || c!=aspect){index=a;scaleIndex=b;Display(cap,c);}
            GUI.Label(new Rect(-315,285,195,40),"Target FPS   "+cap,label);
            if(GUI.Button(new Rect(-117,288,42,38),"-",button)) Display(cap-1,aspect);
            if(GUI.Button(new Rect(264,288,42,38),"+",button)) Display(cap+1,aspect);
            int target=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(-61,300,310,25),cap,15,120));
            if(target!=cap) Display(target,aspect);
            if(GUI.Button(new Rect(-307,341,613,40),HideWithController?"Connected controller     Hide touch controls":"Connected controller     Keep touch controls",button))
            {HideWithController=!HideWithController;Store();}
            if(GUI.Button(new Rect(-307,391,613,40),HoldView?"Eye button     Hold to view character":"Eye button     Toggle character view",button))
            {HoldView=!HoldView;Store();}
            label.fontSize=13;
            GUI.Label(new Rect(-307,448,613,35),failed?"Session log unavailable":"Session.log in Documents resets on launch",label);
        }
        GUI.matrix=matrix;GUI.color=color;
    }
}
