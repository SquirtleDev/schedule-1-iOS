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
        PlayerPrefs.Save();
        Interval=minutes[index]*60;
        summary="";
    }
    void Update()
    {
        if(!DeviceMenu.Home) Open=false;
        if(!fps && !stats) return;
        ++frames;
        float t=Time.unscaledTime;
        if(t-sample<.5f) return;
        summary=fps?Mathf.RoundToInt(frames/(t-sample))+" FPS  ":"";
        if(stats) summary+=((t-sample)*1000/frames).ToString("F1")+" ms   Unity "+
            (Profiler.GetTotalAllocatedMemoryLong()>>20)+" MB   Reserved "+(Profiler.GetTotalReservedMemoryLong()>>20)+" MB";
        frames=0;sample=t;
    }
    public static bool Captures(Vector2 pos)
    {
        return Open || (DeviceMenu.Home && Mathf.Abs(pos.x-Screen.width*.5f)<Screen.height*.055f &&
            pos.y>Screen.safeArea.yMax-Screen.height*.11f);
    }
    GUIStyle button,label;
    void OnGUI()
    {
        if(!DeviceMenu.Home && summary.Length==0) return;
        if(button==null)
        {
            button=new GUIStyle(GUI.skin.button){fontStyle=FontStyle.Bold};
            label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
        }
        var matrix=GUI.matrix;
        var color=GUI.color;
        float scale=Screen.height/540f;
        GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.width*.5f,0),Quaternion.identity,Vector3.one*scale);
        float top=(Screen.height-Screen.safeArea.yMax)/scale+5;
        label.fontSize=13;
        if(summary.Length>0) GUI.Label(new Rect(-230,top+(DeviceMenu.Home?44:0),460,24),summary,label);
        if(DeviceMenu.Home)
        {
            if(GUI.Button(new Rect(-21,top,42,42),gear,button)) Open=!Open;
            if(Open)
            {
                GUI.color=new Color(.055f,.065f,.06f,.99f);
                GUI.DrawTexture(new Rect(-237,83,474,386),Texture2D.whiteTexture);
                GUI.color=new Color(.47f,.84f,.39f);
                label.fontSize=24;
                GUI.Label(new Rect(-226,94,452,46),"DEVICE SETTINGS",label);
                GUI.color=Color.white;
                button.fontSize=17;
                if(GUI.Button(new Rect(-211,151,422,46),fps?"FPS counter   ON":"FPS counter   OFF",button)){fps=!fps;Store();}
                if(GUI.Button(new Rect(-211,204,422,46),stats?"Frame time and memory   ON":"Frame time and memory   OFF",button)){stats=!stats;Store();}
                label.fontSize=17;
                GUI.Label(new Rect(-211,260,422,30),"Autosave interval",label);
                for(int i=0;i<4;i++)
                {
                    GUI.color=i==index?new Color(.44f,1,.48f):Color.white;
                    if(GUI.Button(new Rect(-211+107*i,300,101,45),intervals[i],button)){index=i;Store();}
                }
                GUI.color=Color.white;
                label.fontSize=14;
                GUI.Label(new Rect(-220,350,440,42),failed?"Session log unavailable":"Session.log in Documents resets on launch",label);
                if(GUI.Button(new Rect(-211,399,422,46),"Done",button)) Open=false;
            }
        }
        GUI.matrix=matrix;GUI.color=color;
    }
}
