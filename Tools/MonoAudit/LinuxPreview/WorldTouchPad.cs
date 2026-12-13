using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using ScheduleOne.PlayerScripts;
using ScheduleOne.Persistence;
using ScheduleOne.Interaction;
using ScheduleOne.PlayerTasks;
using ScheduleOne.UI;
using ScheduleOne.UI.Phone;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// Contacts own their action until release. A swipe crossing a button never presses it.
public sealed class WorldTouchPad : MonoBehaviour
{
    enum Mode { Menu, Loading, Walk, Drive, Phone, Work, Panel }
    const int Stick=0, Edit=1, Save=2, Pause=3, Use=4, PhoneKey=5, Jump=6, Back=7,
        Look=-2, CursorFinger=-3, Free=-1;
    const string Pref="TouchLayout.v2";
    struct Key
    {
        public float x,y;
        public string label, sprite;
        public GamepadButton button;
        public Key(float x,float y,string label,GamepadButton button=default,string sprite=null)
        { this.x=x;this.y=y;this.label=label;this.button=button;this.sprite=sprite; }
    }
    readonly Key[] keys={
        new Key(1.7f,1.7f,"Move"), new Key(.65f,-.58f,"Edit"), new Key(1.8f,-.58f,"Save"),
        new Key(-.64f,-.58f,"II",GamepadButton.Start),
        new Key(-2.6f,2.4f,"Use",GamepadButton.West,"X"),
        new Key(-.72f,-1.85f,"Phone",GamepadButton.North,"Y"),
        new Key(-1.05f,2.05f,"Jump",GamepadButton.South,"A"),
        new Key(-1.05f,.77f,"Duck",GamepadButton.East,"B"),
        new Key(1.65f,3.8f,"Run",GamepadButton.LeftStick),
        new Key(-2.02f,-.62f,"Light",GamepadButton.RightStick),
        new Key(-4f,1.05f,"Alt",GamepadButton.LeftTrigger,"L2"),
        new Key(-2.6f,1.05f,"Act",GamepadButton.RightTrigger,"R2"),
        new Key(3.55f,.65f,"Prev",GamepadButton.LeftShoulder,"L1"),
        new Key(4.7f,.65f,"Next",GamepadButton.RightShoulder,"R1"),
        new Key(4.15f,3f,"View",GamepadButton.DpadUp,"DPad_Up"),
        new Key(4.15f,1.88f,"Stow",GamepadButton.DpadDown,"DPad_Down"),
        new Key(3f,3f,"Texts",GamepadButton.DpadLeft,"DPad_Left"),
        new Key(5.3f,3f,"Map",GamepadButton.DpadRight,"DPad_Right"),
        new Key(-1f,2.45f,"Gas",GamepadButton.RightTrigger,"R2"),
        new Key(-1f,.88f,"Brake",GamepadButton.LeftTrigger,"L2"),
        new Key(-2.6f,1f,"Park",GamepadButton.South,"A"),
        new Key(-2.6f,2.4f,"Exit",GamepadButton.West,"X")
    };
    [System.Serializable] struct Placement { public Vector2 pos; public float scale,alpha; }
    [System.Serializable] class Settings
    {
        public Placement[] items;
        public float move=1, look=1, opacity=.65f;
        public bool floating, ps, extras;
    }
    struct Finger { public int id,role; public Vector2 last,offset; }
    readonly Finger[] fingers=new Finger[16];
    Settings cfg;
    Mode mode,editingMode;
    bool editing, wanted, oldMouse, quitting, inMenu, near, mouseDown;
    int selected;
    float unit, refresh, labelUntil;
    Rect safe;
    Vector2 origin, pointer;
    bool moving;
    Gamepad pad;
    Mouse mouse;
    GamepadState previous;
    Texture2D circle;
    GUIStyle text;
    Sprite[] icons;
    LoadManager loader;
    SaveManager saves;
    LoadingScreen loading;
    PauseMenu pause;
    InteractionManager interaction;
    PlayerCamera cameraRig;
    Phone phone;
    TaskManager tasks;
    string saveLabel="Save";
    bool saving;
    public Vector2 InteractionCenter => Center(Use);
    public Vector2 JumpCenter => Center(Jump);
    public Vector2 PhoneCenter => Center(PhoneKey);
    public Vector2 MoveCenter => Center(Stick);
    public Vector2 LookCenter => new Vector2(safe.xMin+safe.width*.66f,safe.center.y);
    public float Radius => Size(Stick);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
#if UNITY_IOS && !UNITY_EDITOR
        Create();
#elif UNITY_EDITOR
        if(Application.isBatchMode && System.Environment.GetEnvironmentVariable("PRIVATE_NEW_GAME")=="1") Create();
#endif
    }
    public static WorldTouchPad Create()
    {
        var existing=FindObjectOfType<WorldTouchPad>();
        if(existing) return existing;
        var host=new GameObject("Touch controls");
        DontDestroyOnLoad(host);
        return host.AddComponent<WorldTouchPad>();
    }

    void Layout()
    {
        safe=Screen.safeArea;
        if(safe.width<=0 || safe.height<=0) safe=new Rect(0,0,Screen.width,Screen.height);
        unit=Mathf.Min(safe.width/15f,safe.height/8.5f);
    }
    Vector2 Center(int i) => Rect.NormalizedToPoint(safe,cfg.items[i].pos);
    float Size(int i) => unit*cfg.items[i].scale*(i==Stick?1.13f:i>=18?.63f:.49f);
    Vector2 Clamp(Vector2 p,float r) => new Vector2(Mathf.Clamp(p.x,safe.xMin+r,safe.xMax-r),Mathf.Clamp(p.y,safe.yMin+r,safe.yMax-r));
    void Defaults()
    {
        cfg=new Settings{items=new Placement[keys.Length]};
        for(int i=0;i<keys.Length;i++)
        {
            var k=keys[i];
            var p=new Vector2((k.x<0?safe.xMax:safe.xMin)+k.x*unit,(k.y<0?safe.yMax:safe.yMin)+k.y*unit);
            cfg.items[i]=new Placement{pos=Rect.PointToNormalized(safe,p),scale=1,alpha=1};
        }
    }
    void Persist()
    {
        PlayerPrefs.SetString(Pref,JsonUtility.ToJson(cfg));
        PlayerPrefs.Save();
    }
    void LoadIcons()
    {
        var prefix=cfg.ps?"DeviceUI/PlayStation_":"DeviceUI/Xbox_";
        icons=new Sprite[keys.Length];
        for(int i=0;i<keys.Length;i++)
        {
            var id=keys[i].sprite;
            if(id==null) continue;
            if(cfg.ps) id=id=="A"?"Cross":id=="B"?"Circle":id=="X"?"Square":id=="Y"?"Triangle":id;
            icons[i]=Resources.Load<Sprite>(prefix+id);
        }
    }
    void Awake()
    {
        Layout();
        if(PlayerPrefs.HasKey(Pref)) cfg=JsonUtility.FromJson<Settings>(PlayerPrefs.GetString(Pref));
        if(cfg==null || cfg.items==null || cfg.items.Length!=keys.Length) Defaults();
        LoadIcons();
        oldMouse=Input.simulateMouseWithTouches;
        pad=InputSystem.AddDevice<Gamepad>();
        circle=new Texture2D(96,96,TextureFormat.RGBA32,false);
        for(int y=0;y<96;y++) for(int x=0;x<96;x++)
            circle.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(47.5f-new Vector2(x-47.5f,y-47.5f).magnitude)));
        circle.Apply(false,true);
        SceneManager.activeSceneChanged+=SceneChanged;
        SceneChanged(default,SceneManager.GetActiveScene());
    }
    void SceneChanged(Scene old,Scene scene)
    {
        inMenu=scene.name=="Menu";
        refresh=0;
        if(editing) { editing=false; Persist(); }
        Release();
    }
    Mode Detect()
    {
        if(Time.unscaledTime>=refresh)
        {
            refresh=Time.unscaledTime+.6f;
            if(!loader) loader=FindObjectOfType<LoadManager>();
            if(!loading) loading=FindObjectOfType<LoadingScreen>(true);
            if(!saves) saves=FindObjectOfType<SaveManager>();
            if(!inMenu && loader && loader.IsGameLoaded)
            {
                if(!pause) pause=FindObjectOfType<PauseMenu>(true);
                if(!interaction) interaction=FindObjectOfType<InteractionManager>();
                if(!tasks) tasks=FindObjectOfType<TaskManager>();
                if(!phone) phone=FindObjectOfType<Phone>(true);
                if(!cameraRig) cameraRig=FindObjectOfType<PlayerCamera>();
            }
        }
        if((loading && loading.IsOpen) || (loader && loader.IsLoading)) return Mode.Loading;
        if(inMenu) return Mode.Menu;
        if(!loader || !loader.IsGameLoaded) return Mode.Loading;
        var player=Player.Local;
        wanted=player && player.CrimeData && player.CrimeData.CurrentPursuitLevel!=PlayerCrimeData.EPursuitLevel.None;
        near=interaction && interaction.HoveredInteractableObject;
        if(pause && pause.IsPaused) return Mode.Panel;
        if(phone && phone.IsOpen) return Mode.Phone;
        if(tasks && tasks.IsTaskActive) return Mode.Work;
        if(cameraRig && cameraRig.ActiveUIElementCount>0) return Mode.Panel;
        return player && player.IsInVehicle?Mode.Drive:Mode.Walk;
    }
    bool Visible(int i)
    {
        var m=editing?editingMode:mode;
        if(m==Mode.Loading || m==Mode.Menu) return false;
        if(i==Edit || i==Pause) return true;
        if(i==Save) return m!=Mode.Work && m!=Mode.Phone;
        if(m==Mode.Panel) return i==Back || i==Jump || (i==PhoneKey && Has(PhoneKey));
        if(m==Mode.Phone) return i==PhoneKey || i==Back || i==Jump || i==12 || i==13;
        if(m==Mode.Work) return i==Back || i==Jump || i==10 || i==11 || i==12 || i==13 || i==Use;
        if(m==Mode.Drive) return i==Stick || i==9 || i>=18;
        if(i==Use) return near || editing || cfg.extras;
        return i<14 || (i<18 && cfg.extras);
    }
    void RequestSave()
    {
        if(!loader || !loader.IsGameLoaded || loader.IsLoading || !saves || saves.IsSaving || saving) return;
        saves.Save();
        saving=saves.IsSaving;
        saveLabel=saving?"Saving":"Check";
        labelUntil=Time.unscaledTime+3;
    }
    bool Has(int role)
    {
        for(int j=0;j<fingers.Length;j++) if(fingers[j].id!=0 && fingers[j].role==role) return true;
        return false;
    }
    int Hit(Vector2 p)
    {
        float closest=1.12f;
        int result=Free;
        for(int i=0;i<keys.Length;i++)
        {
            if(!Visible(i)) continue;
            float distance=(p-Center(i)).magnitude/Size(i);
            if(distance<closest) { closest=distance;result=i; }
        }
        return result;
    }
    int Begin(Vector2 p)
    {
        if(editing && Tray.Contains(p)) return EditorHit(p);
        int hit=Hit(p);
        if(editing)
        {
            if(hit>=0) selected=hit;
            return hit;
        }
        if(hit==Edit)
        {
            editing=true;
            editingMode=mode==Mode.Panel?Mode.Walk:mode;
            selected=Stick;
            trayTop=false;
            return Free;
        }
        if(hit==Save) { RequestSave();return Free; }
        if(hit>0) return hit;
        if(mode==Mode.Phone || mode==Mode.Work || mode==Mode.Panel) return Has(CursorFinger)?Free:CursorFinger;
        if(mode!=Mode.Walk && mode!=Mode.Drive) return Free;
        if((hit==Stick || (cfg.floating && p.x<safe.xMin+safe.width*.42f && p.y<safe.yMin+safe.height*.67f)) && !Has(Stick))
        {
            origin=cfg.floating?Clamp(p,Radius):MoveCenter;
            return Stick;
        }
        if(p.y<safe.yMin+unit && Mathf.Abs(p.x-safe.center.x)<unit*5 && !Has(CursorFinger)) return CursorFinger;
        return Has(Look)?Free:Look;
    }
    int pointerUntil=-1;
    void MouseEvent(Vector2 pos,bool down)
    {
        // Mouse events queued here reach input actions on the next update.
        // Keep the drop target through button-up even with a legacy mouse attached.
        if(!mouseDown && !down)
        {
            ScheduleOne.GameInput.DevicePointerDown=Time.frameCount<=pointerUntil;
            return;
        }
        pointerUntil=Time.frameCount+2;
        // Present the position paired with the button event processed this frame.
        ScheduleOne.GameInput.DevicePointerPosition=mouseDown?pointer:pos;
        ScheduleOne.GameInput.DevicePointerDown=true;
        if(mouse==null || !mouse.added) mouse=InputSystem.AddDevice<Mouse>();
        var delta=mouseDown?pos-pointer:Vector2.zero;
        if(mouseDown!=down || delta.sqrMagnitude>0)
            InputSystem.QueueStateEvent(mouse,new MouseState{position=pos,delta=delta}.WithButton(MouseButton.Left,down));
        pointer=pos;
        mouseDown=down;
    }
#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void DeviceControllerLight(int phase);
    float refreshLight;
    int lightPhase=-1;
#endif
    void Update()
    {
        Layout();
        var next=Detect();
#if UNITY_IOS && !UNITY_EDITOR
        bool alarm=wanted && next!=Mode.Menu && next!=Mode.Loading;
        int phase=alarm?1+(Mathf.FloorToInt(Time.unscaledTime*3f)&1):0;
        if(phase!=lightPhase || Time.unscaledTime>=refreshLight)
        {
            DeviceControllerLight(phase);
            lightPhase=phase;
            refreshLight=Time.unscaledTime+2f;
        }
#endif
        if(next!=mode)
        {
            // Preserve a held phone toggle until the physical finger comes up.
            // Releasing and re-pressing it during the menu animation closes the app.
            if(next==Mode.Menu || next==Mode.Loading) Release();
            else for(int i=0;i<fingers.Length;i++)
                if(fingers[i].role!=PhoneKey && fingers[i].role!=Pause && fingers[i].role!=Back)
                    fingers[i]=default;
            mode=next;
            if(editing && (mode==Mode.Menu || mode==Mode.Loading)) { editing=false; Persist(); }
        }
        if(saving && (!saves || !saves.IsSaving))
        {
            saving=false;
            saveLabel=saves && !SaveManager.SaveError && saves.SecondsSinceLastSave<3?"Saved":"Check";
            labelUntil=Time.unscaledTime+2;
        }
        if(!saving && Time.unscaledTime>labelUntil) saveLabel="Save";
        Input.simulateMouseWithTouches=!editing && (mode==Mode.Menu ||
            (!Has(PhoneKey) && !Has(Back) && (mode==Mode.Panel || mode==Mode.Work || mode==Mode.Phone)));
        if(mode==Mode.Menu || mode==Mode.Loading) return;
        var screen=Touchscreen.current;
        var state=new GamepadState();
        bool pointing=false;
        moving=false;
        Vector2 pos=pointer;
        if(screen!=null && unit>0 && (Application.isFocused || Application.isBatchMode))
        {
            var touches=screen.touches;
            for(int j=0;j<touches.Count && j<fingers.Length;j++)
            {
                var t=touches[j];
                ref var f=ref fingers[j];
                if(!t.press.isPressed) { f=default;continue; }
                int id=t.touchId.ReadValue();
                var p=t.position.ReadValue();
                if(f.id!=id)
                {
                    if(t.phase.ReadValue()!=TouchPhase.Began) continue;
                    int role=Begin(p);
                    f=new Finger{id=id,role=role,last=p,offset=role>=0?Center(role)-p:Vector2.zero};
                    if(!editing && role==CursorFinger) pos=p;
                }
                int r=f.role;
                if(editing)
                {
                    if(r>=0) cfg.items[r].pos=Rect.PointToNormalized(safe,Clamp(p+f.offset,Size(r)));
                    else if(r<=-10) Slide(-10-r,p);
                }
                else if(r==Stick)
                {
                    moving=true;
                    var motion=Vector2.ClampMagnitude((p-origin)*cfg.move/(Radius*.78f),1);
                    if(mode==Mode.Drive) motion.y=0;
                    state.leftStick=motion;
                }
                else if(r==Look)
                {
                    float dt=Mathf.Clamp(Time.unscaledDeltaTime,.008f,.04f);
                    var swipe=(p-f.last)*(cfg.look/(unit*8*dt));
                    float length=swipe.magnitude;
                    // Invert the default stick dead zone for finger deltas only.
                    if(length>.0001f)
                    {
                        var settings=InputSystem.settings;
                        float response=Mathf.Lerp(settings.defaultDeadzoneMin,settings.defaultDeadzoneMax,length);
                        state.rightStick=swipe*(response/length);
                    }
                }
                else if(r==CursorFinger) { pointing=true; pos=p; }
                else if(r>=Pause && Visible(r))
                {
                    var b=keys[r].button;
                    if(b==GamepadButton.LeftTrigger) state.leftTrigger=1;
                    else if(b==GamepadButton.RightTrigger) state.rightTrigger=1;
                    else state=state.WithButton(b);
                }
                f.last=p;
            }
        }
        if(editing) { state=default;pointing=false; }
        Send(state);
        MouseEvent(pos,pointing);
    }
    void Send(GamepadState state)
    {
        if(pad==null || !pad.added) return;
        if(previous.buttons==state.buttons && previous.leftStick==state.leftStick &&
            previous.rightStick==state.rightStick && previous.leftTrigger==state.leftTrigger &&
            previous.rightTrigger==state.rightTrigger) return;
        InputSystem.QueueStateEvent(pad,state);
        previous=state;
    }
    void Release()
    {
        System.Array.Clear(fingers,0,fingers.Length);
        moving=false;
        Send(default);
        MouseEvent(pointer,false);
    }
    void OnApplicationFocus(bool focus) { if(!focus) Release(); }
    void OnApplicationPause(bool paused) { if(paused) { Release(); if(editing) Persist(); } }
    void OnApplicationQuit() { quitting=true; }
    void OnDestroy()
    {
        SceneManager.activeSceneChanged-=SceneChanged;
        ScheduleOne.GameInput.DevicePointerDown=false;
        Input.simulateMouseWithTouches=oldMouse;
        if(!quitting && Application.isPlaying)
        {
            if(pad!=null && pad.added) InputSystem.RemoveDevice(pad);
            if(mouse!=null && mouse.added) InputSystem.RemoveDevice(mouse);
        }
        if(circle) Destroy(circle);
    }

    bool trayTop;
    Rect Tray => new Rect(safe.xMin,trayTop?safe.yMax-2.25f*unit:safe.yMin,safe.width,2.25f*unit);
    Rect Cell(int column,int row)
    {
        var t=Tray;
        float width=t.width/(row==0?5:7);
        return new Rect(t.x+width*column,t.y+row*t.height*.5f,width,t.height*.5f);
    }
    int EditorHit(Vector2 p)
    {
        for(int i=0;i<5;i++) if(Cell(i,0).Contains(p)) return -10-i;
        for(int i=0;i<7;i++) if(Cell(i,1).Contains(p))
        {
            switch(i)
            {
                case 0: trayTop=!trayTop; break;
                case 1: cfg.ps=!cfg.ps; LoadIcons();break;
                case 2: cfg.floating=!cfg.floating;break;
                case 3: cfg.extras=!cfg.extras;break;
                case 4: editingMode=editingMode==Mode.Walk?Mode.Drive:editingMode==Mode.Drive?Mode.Work:
                    editingMode==Mode.Work?Mode.Phone:Mode.Walk; selected=Visible(Stick)?Stick:Back;break;
                case 5: Defaults(); LoadIcons();selected=Visible(Stick)?Stick:Back;break;
                case 6: Persist();editing=false;Release();break;
            }
            break;
        }
        return Free;
    }
    float Slider(int i)
    {
        switch(i)
        {
            case 0:return Mathf.InverseLerp(.6f,1.65f,cfg.items[selected].scale);
            case 1:return Mathf.InverseLerp(.25f,1,cfg.items[selected].alpha);
            case 2:return Mathf.InverseLerp(.25f,1,cfg.opacity);
            case 3:return Mathf.InverseLerp(.45f,2,cfg.move);
            default:return Mathf.InverseLerp(.35f,2.5f,cfg.look);
        }
    }
    void Slide(int i,Vector2 p)
    {
        Rect r=Cell(i,0);
        float v=Mathf.InverseLerp(r.xMin+.2f*unit,r.xMax-.2f*unit,p.x);
        switch(i)
        {
            case 0:cfg.items[selected].scale=Mathf.Lerp(.6f,1.65f,v);
                cfg.items[selected].pos=Rect.PointToNormalized(safe,Clamp(Center(selected),Size(selected)));break;
            case 1:cfg.items[selected].alpha=Mathf.Lerp(.25f,1,v);break;
            case 2:cfg.opacity=Mathf.Lerp(.25f,1,v);break;
            case 3:cfg.move=Mathf.Lerp(.45f,2,v);break;
            case 4:cfg.look=Mathf.Lerp(.35f,2.5f,v);break;
        }
    }
    static Rect GuiRect(Rect r) => new Rect(r.x,Screen.height-r.yMax,r.width,r.height);
    void Fill(Rect r,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(GuiRect(r),Texture2D.whiteTexture);
    }
    void Label(Rect rect,string value,float alpha=1)
    {
        GUI.color=new Color(1,1,1,alpha);
        GUI.Label(GuiRect(rect),value,text);
    }
    readonly string[] sliderLabels={"Size","Button opacity","HUD opacity","Move speed","Look speed"};
    void DrawEditor()
    {
        Fill(Tray,new Color(.025f,.045f,.055f,.98f));
        for(int i=0;i<5;i++)
        {
            var r=Cell(i,0);
            Label(new Rect(r.x,r.y+.4f*unit,r.width,.55f*unit),sliderLabels[i]);
            var track=new Rect(r.x+.2f*unit,r.y+.22f*unit,r.width-.4f*unit,.09f*unit);
            Fill(track,Color.gray);
            track.width*=Slider(i);
            Fill(track,Color.green);
            Fill(new Rect(track.xMax-.07f*unit,track.center.y-.14f*unit,.14f*unit,.28f*unit),Color.white);
        }
        for(int i=0;i<7;i++)
        {
            var r=Cell(i,1);
            r.xMin+=3;r.xMax-=3;r.yMin+=3;r.yMax-=3;
            Fill(r,i==6?new Color(.02f,.43f,.25f):new Color(.11f,.17f,.21f));
            Label(r,i==0?(trayTop?"Dock low":"Dock high"):i==1?(cfg.ps?"PS":"Xbox"):
                i==2?(cfg.floating?"Floating":"Fixed"):i==3?(cfg.extras?"Full":"Compact"):
                i==4?(editingMode==Mode.Drive?"Drive":editingMode==Mode.Work?"Task":editingMode==Mode.Phone?"Phone":"On foot"):
                i==5?"Reset":"Done");
        }
    }
    void Disc(Vector2 p,float r,Color c)
    {
        GUI.color=c;
        GUI.DrawTexture(new Rect(p.x-r,Screen.height-p.y-r,r*2,r*2),circle);
    }
    void DrawKey(int i,Color glow)
    {
        float r=Size(i);
        var center=i==Stick && moving?origin:Center(i);
        bool active=editing?selected==i:i==Stick?moving:Has(i);
        float a=editing?1f:cfg.opacity*cfg.items[i].alpha;
        glow.a=a*(active?.48f:.10f);
        Disc(center,r*1.10f,glow);
        glow.a=a*(active?1:.6f);
        Disc(center,r,glow);
        Disc(center,r-Mathf.Max(1,unit*.024f),new Color(.035f,.055f,.07f,.84f*a));
        if(i==Stick)
        {
            Disc(center+previous.leftStick*r*.56f,r*.44f,new Color(1,1,1,.62f*a));
            return;
        }
        var icon=icons[i];
        var label=i==Save?saveLabel:i==Back && mode!=Mode.Walk?"Back":
            i==Jump && (mode==Mode.Panel || mode==Mode.Phone)?"OK":keys[i].label;
        if(icon)
        {
            var src=icon.rect;
            var tex=icon.texture;
            float scale=1.1f*r/Mathf.Max(src.width,src.height);
            float w=src.width*scale,h=src.height*scale;
            GUI.color=new Color(1,1,1,Mathf.Min(1,a*1.45f));
            GUI.DrawTextureWithTexCoords(new Rect(center.x-w/2,Screen.height-center.y-h/2-r*.21f,w,h),tex,
                new Rect(src.x/tex.width,src.y/tex.height,src.width/tex.width,src.height/tex.height));
        }
        text.fontSize=Mathf.Max(10,Mathf.RoundToInt(r*(icon?.41f:.48f)));
        Label(new Rect(center.x-r,center.y-r-(icon?.54f*r:0),2*r,2*r),label,Mathf.Min(1,a*1.45f));
    }
    void OnGUI()
    {
        if(Event.current.type!=EventType.Repaint || !circle || unit<=0 || mode==Mode.Menu || mode==Mode.Loading) return;
        if(text==null)
        {
            text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
            text.normal.textColor=Color.white;
        }
        var color=GUI.color;
        Color glow=wanted?Color.Lerp(new Color(1,.08f,.1f),new Color(.1f,.4f,1),
            .5f+.5f*Mathf.Sin(Time.unscaledTime*9f)):new Color(.24f,1,.55f);
        for(int i=0;i<keys.Length;i++) if(Visible(i)) DrawKey(i,glow);
        if(mouseDown) Disc(pointer,unit*.09f,Color.white);
        text.fontSize=Mathf.Max(10,Mathf.RoundToInt(unit*.23f));
        if(editing) DrawEditor();
        GUI.color=color;
    }
}
