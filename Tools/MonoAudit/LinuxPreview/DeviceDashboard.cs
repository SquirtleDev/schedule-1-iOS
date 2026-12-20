using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public sealed class DeviceDashboard : MonoBehaviour
{
    const string Endpoint="https://raw.githubusercontent.com/SquirtleDev/schedule-1-iOS/main/version.json";
    [Serializable] class Manifest { public string version=""; }
    string update;
    bool entered;
    int tab;
    Vector2 scroll;
    GUIStyle text;
    Texture2D header;
    float sample;
    string storage="Saves …",heat="—";
    float pad=-1,phone=-1;
    System.Threading.Tasks.Task<string> sizes;
    static readonly string[][] notes={
        new[]{"World loading","Temporary graphics profile and paced save loading.","Controls","First launch setup, pinch resizing and trash bag interaction.","Settings","Fog, phone rotation and vibration strength.","Touch","Hammer, punch, camera pad and a single Escape button.","Prologue","Warmer sun and matte sand."},
        new[]{"Menu","Updated character rendering and darkened the changelog. Overlays wait for the RV.","Touch","Quick taps use a single cursor.","Tilt","Hold an item with one finger and tilt with another."},
        new[]{"Escape","Tap X near Pause to go back or leave an interaction.","Haptics","Engine pulses respond to speed and throttle. Running adds light footsteps.","Menu character","Restore the body when the menu rig is hidden."},
        new[]{"Display","Full resolution by default, thermal scaling and adjustable view distance.","Controls","Separate crouch and jump, a larger layout editor and contextual Use.","Driving","Launch and impact feedback on supported controllers.","Menu","Battery, storage, release history and update indicator.","Rendering","Repaired shop and property sign materials."},
        new[]{"Touch","Hotbar taps, split stacks, pause, hold or toggle view.","Display","Screen fit and 15–120 FPS targets.","Characters","Player animation and equipment fixes.","Loading","Scene cleanup and session diagnostics."},
        new[]{"Prologue","Repaired RV dialogue progression.","Graphics","Restored full-size maps and corrected beam rendering.","Menu","Social links, autosave intervals and performance overlay."},
        new[]{"Controls","Editable touch layout and drag input.","Saves","Tutorial checkpoints.","Graphics","Mobile lighting and material fixes."},
        new[]{"iPhone port","Offline gameplay and controller support.","World","Menu, tutorial and town scenes."}
    };
    public static bool Captures(Vector2 p)
    {
        p.y=Screen.height-p.y;
        return DeviceMenu.Home && Panel.Contains(p);
    }
    static Rect Panel {
        get {
            var a=Screen.safeArea;
            float w=Mathf.Min(a.width*.19f,a.height*.35f);
            return new Rect(a.xMax-w-a.width*.019f,Screen.height-a.yMax+a.height*.19f,w,a.height*.57f);
        }
    }
    IEnumerator Fetch(string url)
    {
        update=null;
        using(var request=UnityWebRequest.Get(url))
        {
            request.timeout=5;
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success) yield break;
            string body=request.downloadHandler.text;
            if(string.IsNullOrEmpty(body)||body.Length>256) yield break;
            try {
                string remote=JsonUtility.FromJson<Manifest>(body)?.version;
                if(Version.TryParse(remote,out var v) && v.Revision>=0 && v.ToString()==remote &&
                    Version.TryParse(Application.version,out var local) && v>local)
                    update="Update v"+v+" available";
            } catch(ArgumentException) {}
        }
    }
#if UNITY_EDITOR
    public static bool Verified;
    IEnumerator Verify()
    {
        var path=Path.Combine(Application.temporaryCachePath,"menu-"+Guid.NewGuid()+".json");
        foreach(string value in new[]{"0.4.7.9",Application.version,"0.4.7.5",null})
        {
            if(value!=null) File.WriteAllText(path,JsonUtility.ToJson(new Manifest{version=value}));
            else File.Delete(path);
            yield return Fetch(new Uri(path).AbsoluteUri);
            if(update!=(value=="0.4.7.9"?"Update v0.4.7.9 available":null))
                throw new Exception("Update pill mismatch "+value+" local "+Application.version);
            Debug.Log("VERSION "+(value??"offline")+" local "+Application.version+" "+(update??"hidden"));
        }
        Verified=true;
    }
#endif
    static string Space(long n)=>n<0?"—":n<1000000000?(n/1000000f).ToString("0.#")+" MB":(n/1000000000f).ToString("0.#")+" GB";
    static string Measure(string root)
    {
        try {
            long total=0;
            if(Directory.Exists(root)) foreach(string file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories))
                total+=new FileInfo(file).Length;
            return "Saves "+Space(total);
        } catch(Exception){return "Saves —";}
    }
    void Update()
    {
        if(!DeviceMenu.Home)
        {
            if(entered && (WorldLoading.Active || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Menu"))
            {StopAllCoroutines();entered=false;update=null;if(header)Destroy(header);}
            return;
        }
        if(!entered)
        {
            entered=true;
            header=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var sheet=Resources.Load<TextAsset>("DeviceUI/Header8");
            header.LoadImage(sheet.bytes,true);
            Resources.UnloadAsset(sheet);
            string root=Path.Combine(Application.persistentDataPath,"Saves");
            sizes=System.Threading.Tasks.Task.Run(()=>Measure(root));
            sample=0;
#if UNITY_EDITOR
            if(Application.isBatchMode) StartCoroutine(Verify());
            else
#endif
            StartCoroutine(Fetch(Endpoint));
        }
        if(Time.unscaledTime<sample) return;
        sample=Time.unscaledTime+3;
        phone=DeviceFeedback.Battery(false);pad=DeviceFeedback.Battery(true);
        heat=DeviceFeedback.Heat;
        if(sizes.IsCompleted) storage=sizes.Result+" · "+Space(DeviceFeedback.Free)+" free";
    }
    public static void Box(Rect r,float shade,float radius=0,float alpha=1)
    {
        GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(shade,shade,shade,alpha),0,radius);
    }
    static void Pill(Rect r)
    {
        Box(r,.43f,r.height/2,.84f);
        r.xMin++;r.xMax--;r.yMin++;r.yMax--;
        Box(r,.055f,r.height/2,.94f);
    }
    void Battery(float x,float b)
    {
        Box(new Rect(x,12,35,18),.94f,3);
        Box(new Rect(x+36,16,3,10),.9f,1);
        Box(new Rect(x+1,13,33,16),.08f,2);
        if(b>=0) GUI.DrawTexture(new Rect(x+2,14,31*b,14),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
            b<.5f?Color.Lerp(Color.red,Color.yellow,2*b):Color.Lerp(Color.yellow,new Color(.51f,.89f,.52f),2*b-1),0,2);
        GUI.Label(new Rect(x+44,0,62,42),b<0?"—":Mathf.RoundToInt(b*100)+"%",text);
    }
    void OnGUI()
    {
        if(LanMenu.Modal || !entered || !DeviceMenu.Home || DeviceSettings.Open) return;
        if(text==null) text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,wordWrap=false,padding=new RectOffset()};
        var m=GUI.matrix;
        var a=Screen.safeArea;
        float s=Mathf.Min(a.height/1000,a.width/1400);
        GUI.matrix=Matrix4x4.TRS(new Vector3(a.center.x-405*s,Screen.height-a.yMin-60*s),Quaternion.identity,Vector3.one*s);
        Pill(new Rect(0,0,810,42));
        text.fontSize=20;
        Box(new Rect(16,12,18,18),.96f,9);
        GUI.Label(new Rect(43,0,128,42),"Controller",text);
        Battery(174,pad);Battery(298,phone);
        GUI.Label(new Rect(400,0,110,42),"· "+heat,text);
        Box(new Rect(280,8,2,26),.36f);Box(new Rect(509,8,2,26),.36f);
        text.fontSize=18;
        GUI.Label(new Rect(524,0,280,42),storage,text);
        var r=Panel;
        s=r.width/320;
        GUI.matrix=Matrix4x4.TRS(r.position,Quaternion.identity,Vector3.one*s);
        float h=r.height/s;
        // IMGUI draws these tint values directly into the linear target.
        bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
        Box(new Rect(0,0,320,h),linear?Mathf.GammaToLinearSpace(14f/255):14f/255);
        GUI.DrawTextureWithTexCoords(new Rect(10,10,300,100),header,new Rect(708f/header.width,1-270f/header.height,585f/header.width,195f/header.height));
        Box(new Rect(10,110,300,h-124),linear?Mathf.GammaToLinearSpace(47f/255):47f/255);
        Box(new Rect(108,122,2,h-150),.37f);
        text.fontSize=14;
        for(int i=0;i<notes.Length;i++)
        {
            var key=new Rect(15,120+42*i,87,36);
            if(GUI.Button(key,GUIContent.none,GUIStyle.none)){tab=i;scroll=Vector2.zero;}
            if(i==tab) Box(key,.88f,5);
            text.normal.textColor=i==tab?Color.black:Color.white;
            GUI.Label(new Rect(key.x+6,key.y,82,36),"v0.4.7."+(notes.Length-i)+(i==tab?"  ›":""),text);
        }
        text.normal.textColor=Color.white;
        var view=new Rect(116,119,190,h-145);
        var lines=notes[tab];
        float content=65+lines.Length*39;
        var e=Event.current;
        if(e.type==EventType.MouseDrag && view.Contains(e.mousePosition)) {scroll.y-=e.delta.y;e.Use();}
        scroll.y=Mathf.Clamp(scroll.y,0,Mathf.Max(0,content-view.height));
        scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,182,content),GUIStyle.none,GUIStyle.none);
        text.fontSize=17;
        GUI.Label(new Rect(6,0,162,28),"v0.4.7."+(notes.Length-tab),text);
        text.fontSize=12;
        GUI.Label(new Rect(6,29,170,23),tab==0?"Latest version":"Earlier version",text);
        for(int i=0;i<lines.Length;i+=2)
        {
            float y=60+i*39;
            Box(new Rect(4,y+8,7,7),.97f,4);
            text.fontSize=14;
            GUI.Label(new Rect(18,y,162,23),lines[i],text);
            text.fontSize=12;text.wordWrap=true;text.alignment=TextAnchor.UpperLeft;
            text.normal.textColor=new Color(.76f,.76f,.76f);
            GUI.Label(new Rect(18,y+25,160,52),lines[i+1],text);
            text.normal.textColor=Color.white;text.wordWrap=false;text.alignment=TextAnchor.MiddleLeft;
        }
        GUI.EndScrollView();
        if(content>view.height) Box(new Rect(305,119+scroll.y*view.height/content,2,view.height*view.height/content),.74f);
        if(update!=null)
        {
            Pill(new Rect(0,h+13,320,41));
            GUI.DrawTexture(new Rect(15,h+25,17,17),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.44f,.78f,.36f),0,9);
            text.fontSize=20;
            GUI.Label(new Rect(43,h+13,275,41),update,text);
        }
        GUI.matrix=m;
    }
}
