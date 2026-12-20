using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Profiling;
using System.IO;
using System;
using ScheduleOne.Persistence;

public sealed class DeviceSettings : MonoBehaviour
{
    public static int Fog=100,Strength=70;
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
        VerticalPhone=PlayerPrefs.GetInt(Key+"verticalPhone")==1;
        scaleIndex=Mathf.Clamp(PlayerPrefs.GetInt(Key+"scale8",4),0,4);
        aspect=Mathf.Clamp(PlayerPrefs.GetInt("ResolutionIndex",0),0,3);
        cap=Mathf.Clamp(PlayerPrefs.GetInt("TargetFPS",60),15,120);
        PlayerPrefs.SetInt("ResolutionIndex",aspect);
        PlayerPrefs.SetInt("TargetFPS",cap);
        dynamicScale=PlayerPrefs.GetInt(Key+"thermal")==1;
        Fog=Mathf.Clamp(PlayerPrefs.GetInt(Key+"fog",100),0,100);
        Strength=Mathf.Clamp(PlayerPrefs.GetInt(Key+"strength",70),0,100);
        Haptics=PlayerPrefs.GetInt(Key+"vibrate",1)==1;
        Triggers=PlayerPrefs.GetInt(Key+"triggers",1)==1;
        mip=Mathf.Clamp(PlayerPrefs.GetInt(Key+"mip"),0,3);
        distance=Mathf.Clamp(PlayerPrefs.GetInt(Key+"distance",100),10,100);
        ProjectBudget=QualitySettings.streamingMipmapsMemoryBudget;
        int ram=SystemInfo.systemMemorySize;
        normalBudget=ram>0 && ram<=4096 ? 384 : Mathf.Clamp(ram*.24f,512,2048);
        QualitySettings.streamingMipmapsMemoryBudget=normalBudget;
        pressureUntil=nextCleanup=0;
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
        PlayerPrefs.SetInt(Key+"verticalPhone",VerticalPhone?1:0);
        PlayerPrefs.SetInt(Key+"scale8",scaleIndex);
        PlayerPrefs.SetInt(Key+"thermal",dynamicScale?1:0);
        PlayerPrefs.SetInt(Key+"fog",Fog);
        PlayerPrefs.SetInt(Key+"strength",Strength);
        PlayerPrefs.SetInt(Key+"vibrate",Haptics?1:0);
        PlayerPrefs.SetInt(Key+"triggers",Triggers?1:0);
        PlayerPrefs.SetInt(Key+"mip",mip);
        PlayerPrefs.SetInt(Key+"distance",distance);
        if(GUIUtility.hotControl==0) PlayerPrefs.Save();
        Interval=minutes[index]*60;
        summary="";
    }
    void Update()
    {
        RecoverBudget();
        Refresh();
        if(!Gear && Open) {Open=false;PlayerPrefs.Save();}
        if(!fps && !stats) return;
        ++frames;
        float t=Time.unscaledTime;
        if(t-sample<.5f) return;
        summary=fps?Mathf.RoundToInt(frames/(t-sample))+" FPS  ":"";
        if(stats) summary+=((t-sample)*1000/frames).ToString("F1")+" ms   Unity "+
            (Profiler.GetTotalAllocatedMemoryLong()>>20)+" MB   Reserved "+(Profiler.GetTotalReservedMemoryLong()>>20)+" MB";
        frames=0;sample=t;
    }
    public static bool HideWithController,VerticalPhone;
    public static bool Paused => pause && pause.IsPaused;
    public static Rect Safe {get;private set;}
    static ScheduleOne.UI.PauseMenu pause;
    static ScheduleOne.UI.MainMenu.SettingsScreen native;
    static ScheduleOne.UI.Handover.HandoverScreen deal;
    static readonly float[] scales={.5f,.65f,.75f,.85f,1f};
    static readonly string[] quality={"50%","65%","75%","85%","100%"};
    static readonly string[] formats={"Full screen","Safe area","16:9","18:9"};
    static readonly float[] thermalFactors={1f,.9f,.75f,.6f};
    static int scaleIndex,aspect,cap,mip,distance=100,thermal;
    static bool dynamicScale;
    public static bool Triggers,Haptics;
    public static float Distance=>distance*.01f;
    Camera worldCamera;
    float originalFar;
    static void Render()
    {
        if(WorldLoading.Active) return;
        var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
#if UNITY_IOS && !UNITY_EDITOR
        if(pipeline && pipeline.renderScale!=1) pipeline.renderScale=1;
        if(QualitySettings.globalTextureMipmapLimit!=mip) QualitySettings.globalTextureMipmapLimit=mip;
        float scale=scales[scaleIndex]*(dynamicScale?thermalFactors[thermal]:1);
        int x=Mathf.RoundToInt(DeviceFeedback.Pixels(true)*scale);
        int y=Mathf.RoundToInt(DeviceFeedback.Pixels(false)*scale);
        if(x>0 && y>0 && (x!=requestedX || y!=requestedY))
        {
            requestedX=x;requestedY=y;
            Screen.SetResolution(x,y,true);
        }
#else
        if(pipeline && !Mathf.Approximately(pipeline.renderScale,scales[scaleIndex])) pipeline.renderScale=scales[scaleIndex];
#endif
    }
#if UNITY_IOS && !UNITY_EDITOR
    static int requestedX,requestedY;
#endif
    float refresh;
    static bool discover=true;
    ScheduleOne.DevUtilities.Settings settings;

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
        Render();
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
    internal static float ProjectBudget { get; private set; }
    static float normalBudget,pressureUntil,nextCleanup;
    internal static int BudgetRevision { get; private set; }
    static void LowMemory()
    {
        float now=Time.realtimeSinceStartup;
        WorldLoading.Mark("low memory");
        pressureUntil=now+90;
        float current=QualitySettings.streamingMipmapsMemoryBudget;
        float budget=Mathf.Min(current,Mathf.Max(192,current*.65f));
        if(now<nextCleanup) return;
        nextCleanup=now+15;
        BudgetRevision++;
        QualitySettings.streamingMipmapsMemoryBudget=budget;
        if(!WorldLoading.Active) Cleanup();
        Debug.LogWarning($"iOS low memory. Streaming budget {budget:F0} MB, allocated {Profiler.GetTotalAllocatedMemoryLong()>>20} MB, reserved {Profiler.GetTotalReservedMemoryLong()>>20} MB");
    }
    static void RecoverBudget()
    {
        if(WorldLoading.Active || pressureUntil<=0 || Time.realtimeSinceStartup<pressureUntil) return;
        float budget=Mathf.Min(normalBudget,QualitySettings.streamingMipmapsMemoryBudget+32);
        QualitySettings.streamingMipmapsMemoryBudget=budget;
        pressureUntil=budget<normalBudget?Time.realtimeSinceStartup+15:0;
    }
    public static void CloseOverlay()
    {
        if(!Open) return;
        Open=false;
        PlayerPrefs.Save();
    }
    static AsyncOperation cleanup;
    public static AsyncOperation Cleanup()
    {
        if(cleanup==null || cleanup.isDone) cleanup=Resources.UnloadUnusedAssets();
        return cleanup;
    }
    static string lastScene;
    static void Scene(UnityEngine.SceneManagement.Scene old,UnityEngine.SceneManagement.Scene next)
    {
        Open=false;
        string previous=string.IsNullOrEmpty(old.name)?lastScene:old.name;
        lastScene=next.name;
        Debug.Log("Scene "+previous+" to "+next.name+" Unity allocated MB "+(Profiler.GetTotalAllocatedMemoryLong()>>20)+" reserved MB "+(Profiler.GetTotalReservedMemoryLong()>>20));
        discover=true;
        Shader.SetGlobalFloat("_DeviceMenuFill",next.name=="Menu"?.86f:0f);
        if(!WorldLoading.Active && previous=="Tutorial" && (next.name=="Menu" || next.name=="Main") && (cleanup==null || cleanup.isDone))
            cleanup=Resources.UnloadUnusedAssets();
    }
    GameObject blocker;
    void LateUpdate()
    {
        bool shielded=Open || WorldTouchPad.Editing;
        if(shielded && !blocker)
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
        if(blocker && blocker.activeSelf!=shielded) blocker.SetActive(shielded);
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
            Shader.SetGlobalFloat("_DeviceMenuFill",lastScene=="Menu"?.86f:0f);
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
            if(!settings) settings=FindObjectOfType<ScheduleOne.DevUtilities.Settings>();
        }
        thermal=DeviceFeedback.Thermal;
        Render();
        var cam=Camera.main;
        if(cam && !cam.targetTexture && (lastScene=="Main" || lastScene=="Tutorial"))
        {
            if(cam!=worldCamera){worldCamera=cam;originalFar=cam.farClipPlane;}
            cam.farClipPlane=Mathf.Max(cam.nearClipPlane+1,originalFar*Distance);
        }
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
    static bool Gear=>!LanMenu.Modal && (DeviceMenu.Home || Paused) && !NativeOpen && !DealOpen;
    static Rect GearRect=>new Rect(Screen.width*.5f-Screen.height*.05f,Screen.height-Screen.safeArea.yMax+4,Screen.height*.10f,Screen.height*.10f);
    public static bool Captures(Vector2 pos)
    {
        pos.y=Screen.height-pos.y;
        return Open || LanMenu.Captures(pos) || DeviceDashboard.Captures(new Vector2(pos.x,Screen.height-pos.y)) || (Gear && GearRect.Contains(pos));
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
    static void Box(Rect r,float shade,float radius=0)=>DeviceDashboard.Box(r,shade,radius);
    bool KeyButton(Rect r,string value,bool selected=false)
    {
        Box(r,selected?.87f:.44f,7);
        button.normal.textColor=selected?Color.black:Color.white;
        GUI.Label(r,value,button);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    void Title(string value,int row)=>GUI.Label(new Rect(34,row*51,335,51),value,label);
    void Toggle(string name,int row,ref bool value)
    {
        Title(name,row);
        float y=row*51;
        Box(new Rect(371,y+13,32,32),.58f,16);
        Box(new Rect(375,y+17,24,24),value?.96f:.2f,12);
        GUI.Label(new Rect(420,y,150,51),value?"On":"Off",label);
        if(GUI.Button(new Rect(366,y,423,51),GUIContent.none,GUIStyle.none)) value=!value;
    }
    int Options(string name,int row,string[] choices,int current)
    {
        Title(name,row);
        for(int i=0;i<choices.Length;i++)
            if(KeyButton(new Rect(369+108*i,row*51+8,101,42),choices[i],i==current)) current=i;
        return current;
    }
    int SliderRow(string title,int row,int value,int min,int max,string suffix)
    {
        Title(title,row);
        float y=row*51;
        if(row==0)
        {
            if(KeyButton(new Rect(369,y+8,52,42),"−")) value--;
            if(KeyButton(new Rect(622,y+8,52,42),"+")) value++;
        }
        var r=new Rect(row==0?444:369,y,row==0?155:305,51);
        int id=GUIUtility.GetControlID(FocusType.Passive);
        var e=Event.current;
        if(e.type==EventType.MouseDown && r.Contains(e.mousePosition)) GUIUtility.hotControl=id;
        if(GUIUtility.hotControl==id && e.isMouse)
        {
            value=Mathf.RoundToInt(Mathf.Lerp(min,max,Mathf.InverseLerp(r.x,r.xMax,e.mousePosition.x)));
            if(e.type==EventType.MouseUp) GUIUtility.hotControl=0;
            e.Use();
        }
        float w=r.width*Mathf.InverseLerp(min,max,value);
        Box(new Rect(r.x,y+24,r.width,10),.15f,5);
        Box(new Rect(r.x,y+24,w,10),.5f,5);
        Box(new Rect(r.x+w-6,y+13,12,32),.96f,4);
        GUI.Label(new Rect(701,y,144,51),suffix,label);
        return Mathf.Clamp(value,min,max);
    }
    void OnGUI()
    {
        if(WorldTouchPad.Editing || DeviceMenu.WaitingForMenu) return;
        if(!Gear && !NativeOpen && !DealOpen && summary.Length==0) return;
        if(button==null)
        {
            button=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),fontSize=19};
            label=new GUIStyle(button){alignment=TextAnchor.MiddleLeft,fontSize=22};
        }
        var matrix=GUI.matrix; var color=GUI.color;
        if(Gear && !Open)
        {
            GUI.color=new Color(1,1,1,.54f);
            if(GUI.Button(GearRect,GUIContent.none,GUIStyle.none)) Open=true;
            var icon=GearRect;
            icon.size*=.58f;icon.center=GearRect.center;
            GUI.DrawTexture(icon,gear,ScaleMode.ScaleToFit,true);
            GUI.color=Color.white;
        }
        button.normal.textColor=Color.white;
        button.fontSize=Mathf.RoundToInt(Screen.height*.026f);
        if(summary.Length>0 && !Open) GUI.Label(new Rect(0,Gear?GearRect.yMax:3,Screen.width,Screen.height*.04f),summary,button);
        if(Gear && Open)
        {
            var a=Screen.safeArea;
            float scale=Mathf.Min(a.height/1040,a.width/960);
            GUI.matrix=Matrix4x4.TRS(new Vector3(a.center.x,Screen.height-a.center.y),Quaternion.identity,Vector3.one*scale);
            Box(new Rect(-462,-488,924,976),.055f);
            Box(new Rect(-438,-406,876,862),.18f);
            button.fontSize=28;
            GUI.Label(new Rect(-200,-486,400,80),"Settings",button);
            if(KeyButton(new Rect(-432,-476,56,56),"×")) CloseOverlay();
            button.fontSize=21;
            if(KeyButton(new Rect(212,-474,226,48),"Edit controls")) WorldTouchPad.Create().OpenEditor();
            button.fontSize=19;
            GUI.BeginGroup(new Rect(-438,-406,876,862));
            int target=SliderRow("Target FPS",0,cap,15,120,cap.ToString());
            int scaleChoice=SliderRow("Render scale",1,scaleIndex,0,4,quality[scaleIndex]);
            var before=(dynamicScale,Triggers,Haptics,HideWithController,VerticalPhone,fps,stats);
            Toggle("Dynamic resolution",2,ref dynamicScale);
            int range=SliderRow("Render distance",3,distance,10,100,distance+"%");
            int fog=SliderRow("Fog",4,Fog,0,100,Fog+"%");
            int detail=3-SliderRow("Texture quality",5,3-mip,0,3,(100f/(1<<mip))+"%");
            int format=Options("Screen fit",6,formats,aspect);
            Toggle("Adaptive triggers",7,ref Triggers);
            Toggle("Haptics",8,ref Haptics);
            int power=SliderRow("Haptics intensity",9,Strength,0,100,Strength+"%");
            Title("Connected controller",10);
            Title("Rotate screen",11);
            button.fontStyle=FontStyle.Italic;
            if(KeyButton(new Rect(369,515,425,42),HideWithController?"Hide touch controls":"Keep touch controls")) HideWithController=!HideWithController;
            button.fontStyle=FontStyle.Normal;
            if(KeyButton(new Rect(369,566,209,42),"Horizontal",!VerticalPhone)) VerticalPhone=false;
            if(KeyButton(new Rect(585,566,209,42),"Vertical",VerticalPhone)) VerticalPhone=true;
            int autosave=Options("Autosave",12,intervals,index);
            Toggle("FPS counter",13,ref fps);
            Toggle("Frame time & memory",14,ref stats);
            button.normal.textColor=Color.gray;
            GUI.Label(new Rect(0,778,876,48),failed?"Session log unavailable":"Session.log in Documents resets on launch",button);
            GUI.EndGroup();
            button.fontSize=15;
            GUI.Label(new Rect(353,456,104,32),"v"+Application.version,button);
            if(!before.Equals((dynamicScale,Triggers,Haptics,HideWithController,VerticalPhone,fps,stats)) ||
                power!=Strength || fog!=Fog || target!=cap || format!=aspect || scaleChoice!=scaleIndex || range!=distance || detail!=mip || autosave!=index)
            {
                Fog=fog;Strength=power;
                distance=range;scaleIndex=scaleChoice;mip=detail;index=autosave;
                Display(target,format);
            }
        }
        GUI.matrix=matrix;GUI.color=color;
    }
}
