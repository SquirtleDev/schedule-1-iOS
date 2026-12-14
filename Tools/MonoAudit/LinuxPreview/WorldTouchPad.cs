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
    const int Stick=0, PhoneKey=1, Light=2, Use=3, Inspect=4, Jump=5,
        Steering=6, CarPhone=7, Exit=8, Brake=9, Pedal=10,
        Punch=11, Edit=12, Save=13, Back=14, Pause=15, Action=16, TiltLeft=17, TiltRight=18, SplitLess=19, SplitMore=20,
        Look=-2, CursorFinger=-3, Free=-1;
    const string Pref="TouchLayout.v4";
    // Atlas bounds in the two supplied landscape reference panels, top-left origin.
    static readonly Rect[] art={
        new Rect(77,213,231,222),new Rect(1326,69,110,109),new Rect(1509,42,126,125),
        new Rect(1371,179,137,136),new Rect(1299,315,120,120),new Rect(1477,289,172,173),
        new Rect(79,600,248,241),new Rect(1347,518,111,109),new Rect(1349,640,115,113),
        new Rect(1347,766,117,115),new Rect(1492,551,147,323),new Rect(1160,182,126,126)
    };
    static readonly GamepadButton[] bindings={
        GamepadButton.LeftStick,GamepadButton.North,GamepadButton.RightStick,
        GamepadButton.West,GamepadButton.LeftTrigger,GamepadButton.South,
        GamepadButton.LeftStick,GamepadButton.North,GamepadButton.West,
        GamepadButton.South,GamepadButton.RightTrigger
    };
    [System.Serializable] struct Placement { public Vector2 pos; public float scale,alpha; }
    [System.Serializable] class Settings
    {
        public Placement[] items;
    }
    struct Finger { public int id,role; public Vector2 last,offset; public float began; public bool held; }
    readonly Finger[] fingers=new Finger[16];
    Settings cfg;
    Mode mode,editingMode;
    bool editing, wanted, oldMouse, quitting, inMenu, near, mouseDown;
    int selected;
    int numberFrame=-1;
    bool toggledView;
    ScheduleOne.UI.Items.ItemUIManager items;
    bool Hidden
    {
        get
        {
            if(!DeviceSettings.HideWithController || editing) return false;
            var pads=Gamepad.all;
            for(int i=0;i<pads.Count;i++) if(pads[i]!=pad && pads[i].enabled) return true;
            return false;
        }
    }
    Rect PauseRect=>new Rect(safe.xMax-unit*1.1f,safe.yMax-unit*1.1f,unit*1.1f,unit*1.1f);
    Rect Tool(int n)=>new Rect(safe.xMin+unit*(.38f+1.35f*n),safe.yMin+unit*1.4f,unit*1.2f,unit);
    bool Splitting=>items && items.IsCurrentlyDragging && !items.IsDraggingCash && items.draggedSlot &&
        items.tempIcon && items.draggedSlot.assignedSlot!=null && items.draggedSlot.assignedSlot.Quantity>1;
    bool Filling=>tasks && tasks.CurrentTask is FillWaterContainer;
    bool Tilting=>mode==Mode.Work && tasks && tasks.IsTaskActive && (Filling ||
        tasks.CurrentTask is ScheduleOne.PlayerTasks.Tasks.PourOntoTargetTask ||
        tasks.CurrentTask is ScheduleOne.PlayerTasks.Tasks.GrowContainerPourTask ||
        tasks.CurrentTask is ScheduleOne.PlayerTasks.Tasks.PourWaterTask ||
        tasks.CurrentTask is ScheduleOne.PlayerTasks.Tasks.PourSoilTask);
    int ToolHit(Vector2 p)
    {
        if(Splitting)
        {
            for(int k=0;k<2;k++) if(Tool(k).Contains(p))
            {
                items.customDragAmount=true;
                if(k==0) items.ControllerDragSubtractQuantity(); else items.ControllerDragAddQuantity();
                return k==0?SplitLess:SplitMore;
            }
        }
        else if(Tilting)
        {
            if(Tool(0).Contains(p)) return TiltLeft;
            if(Tool(1).Contains(p)) return TiltRight;
        }
        return Look;
    }
    float unit, refresh, labelUntil;
    Rect safe;
    Vector2 origin, pointer;
    Gamepad pad;
    Mouse mouse;
    GamepadState previous;
    Texture2D circle;
    GUIStyle text;
    readonly Texture2D[] icons=new Texture2D[art.Length];
    PlayerInventory inventory;
    ScheduleOne.Cutscenes.IntroManager intro;
    ScheduleOne.CharacterCreator.CharacterCreator creator;
    float nextSave;
    bool touchCrouch;
    PlayerMovement movement;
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
    public Vector2 LookCenter => new Vector2(safe.xMin+safe.width*.52f,safe.center.y);
    public float Radius => Size(Stick);
#if UNITY_EDITOR
    public Vector2 MoveInput => previous.leftStick;
#endif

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
        safe=DeviceSettings.Safe.width>0?DeviceSettings.Safe:Screen.safeArea;
        if(safe.width<=0 || safe.height<=0) safe=new Rect(0,0,Screen.width,Screen.height);
        unit=Mathf.Min(safe.width/15f,safe.height/8.5f);
    }
    Vector2 Center(int i)
    {
        if(i>=art.Length) return new Vector2(safe.xMin+unit*(i==Edit?.7f:2),safe.yMax-unit*.7f);
        return Rect.NormalizedToPoint(safe,cfg.items[i].pos);
    }
    float Size(int i) => i>=art.Length?.59f*unit:safe.width*art[i].width/3344f*cfg.items[i].scale;
    Vector2 Extent(int i) => new Vector2(Size(i),i==Pedal?Size(i)*art[i].height/art[i].width:Size(i));
    Vector2 Clamp(Vector2 p,int i)
    {
        var e=Extent(i);
        return new Vector2(Mathf.Clamp(p.x,safe.xMin+e.x,safe.xMax-e.x),Mathf.Clamp(p.y,safe.yMin+e.y,safe.yMax-e.y));
    }
    void Defaults()
    {
        cfg=new Settings{items=new Placement[art.Length]};
        for(int i=0;i<art.Length;i++)
        {
            var c=art[i].center;
            float y=i<Steering||i==Punch?c.y/478f:(c.y-480)/461f;
            float x=c.x*safe.width/1672f;
            cfg.items[i]=new Placement{pos=new Vector2(x/safe.width,1-y),scale=1,alpha=1f};
            cfg.items[i].pos=Rect.PointToNormalized(safe,Clamp(Center(i),i));
        }
    }
    void Persist()
    {
        PlayerPrefs.SetString(Pref,JsonUtility.ToJson(cfg));
        PlayerPrefs.Save();
    }
    static Texture2D Fist()
    {
        var tex=new Texture2D(128,128,TextureFormat.RGBA32,false);
        for(int y=0;y<128;y++) for(int x=0;x<128;x++)
        {
            float radius=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,63.5f));
            var color=radius>63?Color.clear:radius>60?new Color(.45f,.62f,.49f):new Color(.095f,.105f,.11f);
            bool finger=false;
            for(int n=0;n<4;n++)
            {
                float dx=x-46-n*13,dy=y-Mathf.Clamp(y,67,86-Mathf.Abs(n-1)*4);
                finger|=dx*dx+dy*dy<35;
            }
            if(finger || (x>=40 && x<=90 && y>=45 && y<=58) ||
               (x>=48 && x<=82 && y>=32 && y<45) ||
               (x>=32 && x<45 && y>=47 && y<=68) ||
               (x>=35 && x<=61 && y>=59 && y<=68 && x<39+(69-y)*3))
                color=Color.white;
            tex.SetPixel(x,y,color);
        }
        tex.Apply(false,true);
        return tex;
    }
    void LoadIcons()
    {
        var source=new Texture2D(2,2,TextureFormat.RGBA32,false);
        source.LoadImage(Resources.Load<TextAsset>("DeviceUI/TouchReference").bytes);
        for(int i=0;i<art.Length;i++)
        {
            var rect=art[i];
            int w=(int)rect.width,h=(int)rect.height;
            if(i==Punch) {icons[i]=Fist();continue;}
            var pixels=source.GetPixels((int)rect.x,source.height-(int)rect.yMax,w,h);
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                var uv=new Vector2((x+.5f)/w-.5f,(y+.5f)/h-.5f);
                int k=y*w+x;
                Color c=pixels[k];
                float edge=i==Pedal?new Vector2(Mathf.Max(0,Mathf.Abs(uv.x)-.12f),
                    Mathf.Max(0,Mathf.Abs(uv.y)-.33f)*h/w).magnitude/.38f:uv.magnitude*2;
                float alpha=Mathf.Clamp01((1-edge)*70);
                if(c.maxColorComponent<.35f) c=new Color(.095f,.105f,.11f);
                if(edge>.944f) c=new Color(.45f,.62f,.49f);
                if((i==Stick || i==Steering) && edge<.55f) c=new Color(.095f,.105f,.11f);
                pixels[k]=alpha<.025f?Color.clear:new Color(c.r/alpha,c.g/alpha,c.b/alpha,alpha);
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels(pixels);tex.Apply(false,true);icons[i]=tex;
        }
        Destroy(source);
    }
    void Awake()
    {
        Layout();
        if(PlayerPrefs.HasKey(Pref)) cfg=JsonUtility.FromJson<Settings>(PlayerPrefs.GetString(Pref));
        if(cfg==null || cfg.items==null || cfg.items.Length!=art.Length) Defaults();
        LoadIcons();
        oldMouse=Input.simulateMouseWithTouches;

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
            if(!inMenu && !intro) intro=FindObjectOfType<ScheduleOne.Cutscenes.IntroManager>(true);
            if(!inMenu && !creator) creator=FindObjectOfType<ScheduleOne.CharacterCreator.CharacterCreator>(true);
            if(!loader) loader=FindObjectOfType<LoadManager>();
            if(!loading) loading=FindObjectOfType<LoadingScreen>(true);
            if(!saves) saves=FindObjectOfType<SaveManager>();
            if(!inMenu && loader && loader.IsGameLoaded)
            {
                if(!movement) movement=FindObjectOfType<PlayerMovement>();
                if(!items) items=FindObjectOfType<ScheduleOne.UI.Items.ItemUIManager>(true);
                if(!inventory) inventory=FindObjectOfType<PlayerInventory>();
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
        if(creator && creator.IsOpen) return Mode.Panel;
        if(intro && intro.isActiveAndEnabled && intro.IsPlaying) return Mode.Work;
        if(phone && phone.IsOpen) return Mode.Phone;
        if(tasks && tasks.IsTaskActive) return Mode.Work;
        if(cameraRig && cameraRig.ActiveUIElementCount>0) return Mode.Panel;
        return player && player.IsInVehicle?Mode.Drive:Mode.Walk;
    }
    bool Visible(int i)
    {
        if(Hidden) return false;
        var m=editing?editingMode:mode;
        if(m==Mode.Drive) return i>=Steering && i<=Pedal;
        if(m==Mode.Walk) return (i>=Stick && i<=Jump) || i==Punch;
        return m==Mode.Phone && i==PhoneKey;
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
        float closest=1.05f;
        int result=Free;
        for(int i=0;i<art.Length;i++)
        {
            if(!Visible(i)) continue;
            var delta=p-Center(i);
            var extent=Extent(i);
            float distance=i==Pedal?Mathf.Max(Mathf.Abs(delta.x)/extent.x,Mathf.Abs(delta.y)/extent.y):delta.magnitude/extent.x;
            if(distance<closest) { closest=distance;result=i; }
        }
        return result;
    }
    bool SelectSlot(Vector2 p)
    {
        if(!inventory || !inventory.HotbarEnabled || !inventory.EquippingEnabled || inventory.SlotUIs==null) return false;
        foreach(var ui in inventory.SlotUIs)
        {
            if(!ui || !ui.isActiveAndEnabled || !(ui.assignedSlot is HotbarSlot slot)) continue;
            var canvas=ui.GetComponentInParent<Canvas>();
            if(canvas && RectTransformUtility.RectangleContainsScreenPoint(ui.Rect,p,
                canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera))
            {
                for(int index=0;index<10;index++)
                    if(inventory.IndexAllSlots(index)==slot)
                    {
                        ScheduleOne.GameInput.DeviceNumber=index+1;
                        if(Application.isBatchMode) Debug.Log("Touch hotbar number "+(index+1));
                        numberFrame=Time.frameCount;
                        return true;
                    }
                return false;
            }
        }
        return false;
    }
    int Begin(Vector2 p)
    {
        if(!editing && DeviceSettings.Captures(p)) return Free;
        if(!editing && !Hidden)
        {
            int tool=ToolHit(p);
            if(tool!=Look) return tool;
            if((mode==Mode.Walk || mode==Mode.Drive) && PauseRect.Contains(p)) return Pause;
            if(mode==Mode.Walk && p.y<safe.yMin+unit*1.7f && SelectSlot(p)) return Free;
        }
        if(editing && Tray.Contains(p)) return EditorHit(p);
        if(mode==Mode.Menu) return DeviceSettings.Captures(p)||Has(CursorFinger)?Free:CursorFinger;
        if(!editing && pause && pause.IsPaused)
        {
            if((p-Center(Edit)).magnitude<Size(Edit))
            {
                editing=true;editingMode=Mode.Walk;selected=Stick;trayTop=true;
                return Free;
            }
            if((p-Center(Save)).magnitude<Size(Save)){RequestSave();return Free;}
        }
        if(!editing && Mathf.Abs(p.x-safe.center.x)<unit*1.35f && p.y>safe.yMax-.7f*unit)
            return mode==Mode.Walk || mode==Mode.Drive || (pause && pause.IsPaused)?Pause:Back;
        int hit=Hit(p);
        if(editing)
        {
            if(hit>=0) selected=hit;
            return hit;
        }
        if(hit==Stick || hit==Steering){origin=Center(hit);return hit;}
        if(hit==Inspect && !DeviceSettings.HoldView) toggledView=!toggledView;
        if(hit==Use && !near) return Action;
        if(hit>=0) return hit;
        if(mode==Mode.Phone || mode==Mode.Work || mode==Mode.Panel) return Has(CursorFinger)?Free:CursorFinger;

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
        if(Time.frameCount>numberFrame+1) ScheduleOne.GameInput.DeviceNumber=0;
        if(next!=Mode.Walk || Hidden || DeviceSettings.HoldView) toggledView=false;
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
            if(Application.isBatchMode) Debug.Log("Touch mode "+mode);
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
        if(mode==Mode.Loading) return;
        if(mode!=Mode.Menu && pad==null) pad=InputSystem.AddDevice<Gamepad>();
        if(mode==Mode.Walk && !editing && saves && !saves.IsSaving && Time.timeScale>0 &&
           Time.unscaledTime>=nextSave && saves.SecondsSinceLastSave>=DeviceSettings.Interval)
        {
            nextSave=Time.unscaledTime+15; RequestSave();
        }
        if(DeviceSettings.Open || (Hidden && (mode==Mode.Walk || mode==Mode.Drive))) { Release();return; }
        var screen=Touchscreen.current;
        var state=new GamepadState();
        bool holdingCrouch=false;
        bool pointing=false;
        Vector2 pos=pointer;
        if(screen!=null && unit>0 && (Application.isFocused || Application.isBatchMode))
        {
            var touches=screen.touches;
            for(int j=0;j<touches.Count && j<fingers.Length;j++)
            {
                var t=touches[j];
                ref var f=ref fingers[j];
                if(!t.press.isPressed)
                {
                    if(f.id!=0 && f.role==Jump && !editing && mode==Mode.Walk &&
                        t.phase.ReadValue()!=TouchPhase.Canceled && !f.held)
                        state=state.WithButton(GamepadButton.South);
                    f=default;continue;
                }
                int id=t.touchId.ReadValue();
                var p=t.position.ReadValue();
                if(f.id!=id)
                {
                    if(t.phase.ReadValue()!=TouchPhase.Began) continue;
                    int role=Begin(p);
                    f=new Finger{id=id,role=role,last=p,began=Time.unscaledTime,offset=role>=0 && role<art.Length?Center(role)-p:Vector2.zero};
                    if(!editing && role==CursorFinger) pos=p;
                }
                int r=f.role;
                if(editing)
                {
                    if(r>=0 && r<art.Length) cfg.items[r].pos=Rect.PointToNormalized(safe,Clamp(p+f.offset,r));
                    else if(r<=-10) Slide(-10-r,p);
                }
                else if(r==Stick || r==Steering)
                {
                    var motion=Vector2.ClampMagnitude((p-origin)/(Size(r)*.78f),1);
                    if(r==Stick && motion.magnitude>.94f)
                        state=state.WithButton(GamepadButton.LeftStick);
                    if(mode==Mode.Drive) motion.y=0;
                    state.leftStick=motion;
                }
                else if(r==TiltLeft || r==TiltRight)
                {
                    var tilt=new Vector2(r==TiltLeft?-1:1,0);
                    if(Filling) state.rightStick=tilt;
                    else state.leftStick=tilt;
                }
                else if(r==Punch) state.rightTrigger=1;
                else if(r==Look)
                {
                    float dt=Mathf.Clamp(Time.unscaledDeltaTime,.008f,.04f);
                    var swipe=(p-f.last)*(1f/(unit*8*dt));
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
                else if(r==Jump)
                {
                    if(Time.unscaledTime-f.began>=.32f)
                    {
                        f.held=true;
                        holdingCrouch=true;
                        if(!touchCrouch && movement && !movement.IsCrouched)
                        {
                            state=state.WithButton(GamepadButton.East);
                            touchCrouch=true;
                        }
                    }
                }
                else if(r==Pedal)
                {
                    if(p.y>Center(r).y) state.rightTrigger=1;
                    else state.leftTrigger=1;
                }
                else if(r==Pause || r==Back) state=state.WithButton(r==Pause?GamepadButton.Start:GamepadButton.East);
                else if(r==Action) state.rightTrigger=1;
                else if(r>=0 && r<art.Length && Visible(r))
                {
                    if(r!=Inspect) state=state.WithButton(bindings[r]);
                }
                f.last=p;
            }
        }
        if(editing) { state=default;pointing=false; }
        // Crouch is a toggle in the original game. A release must go through
        // the same button so the game's clearance check still runs.
        if(touchCrouch && !holdingCrouch && mode==Mode.Walk && !editing &&
           (previous.buttons & (1u<<(int)GamepadButton.East))==0)
        {
            if(movement && movement.IsCrouched) state=state.WithButton(GamepadButton.East);
            touchCrouch=false;
        }
        ScheduleOne.GameInput.DeviceView=mode==Mode.Walk && !editing && (toggledView || (DeviceSettings.HoldView && Has(Inspect)));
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
        toggledView=false;
        ScheduleOne.GameInput.DeviceView=false;
        ScheduleOne.GameInput.DeviceNumber=0;
        System.Array.Clear(fingers,0,fingers.Length);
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
        foreach(var icon in icons) if(icon) Destroy(icon);
        if(circle) Destroy(circle);
    }

    bool trayTop;
    Rect Tray => new Rect(safe.xMin,trayTop?safe.yMax-2.25f*unit:safe.yMin,safe.width,2.25f*unit);
    Rect Cell(int column,int row)
    {
        var t=Tray;
        float width=t.width/(row==0?2:4);
        return new Rect(t.x+width*column,t.y+row*t.height*.5f,width,t.height*.5f);
    }
    int EditorHit(Vector2 p)
    {
        for(int i=0;i<2;i++) if(Cell(i,0).Contains(p)) return -10-i;
        if(Cell(0,1).Contains(p)) trayTop=!trayTop;
        else if(Cell(1,1).Contains(p))
        {
            editingMode=editingMode==Mode.Walk?Mode.Drive:Mode.Walk;
            selected=editingMode==Mode.Walk?Stick:Steering;
        }
        else if(Cell(2,1).Contains(p)) Defaults();
        else if(Cell(3,1).Contains(p)){Persist();editing=false;Release();}
        return Free;
    }
    void Slide(int i,Vector2 p)
    {
        Rect r=Cell(i,0);
        float v=Mathf.InverseLerp(r.xMin+.2f*unit,r.xMax-.2f*unit,p.x);
        if(i==0)
        {
            cfg.items[selected].scale=Mathf.Lerp(.6f,selected==Pedal?1.4f:1.65f,v);
            cfg.items[selected].pos=Rect.PointToNormalized(safe,Clamp(Center(selected),selected));
        }
        else cfg.items[selected].alpha=Mathf.Lerp(.15f,1,v);
    }
    static Rect GuiRect(Rect r) => new Rect(r.x,Screen.height-r.yMax,r.width,r.height);
    void Fill(Rect r,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(GuiRect(r),Texture2D.whiteTexture);
    }
    void Label(Rect rect,string value)
    {
        GUI.color=Color.white;
        GUI.Label(GuiRect(rect),value,text);
    }
    void DrawEditor()
    {
        Fill(Tray,new Color(.025f,.045f,.055f,.98f));
        for(int i=0;i<2;i++)
        {
            var r=Cell(i,0);
            Label(new Rect(r.x,r.y+.4f*unit,r.width,.55f*unit),i==0?"Size":"Opacity");
            var track=new Rect(r.x+.2f*unit,r.y+.22f*unit,r.width-.4f*unit,.09f*unit);
            Fill(track,Color.gray);
            track.width*=i==0?Mathf.InverseLerp(.6f,selected==Pedal?1.4f:1.65f,cfg.items[selected].scale):
                Mathf.InverseLerp(.15f,1,cfg.items[selected].alpha);
            Fill(track,Color.green);
        }
        for(int i=0;i<4;i++)
        {
            var r=Cell(i,1);
            r.xMin+=3;r.xMax-=3;r.yMin+=3;r.yMax-=3;
            Fill(r,i==3?new Color(.02f,.43f,.25f):new Color(.11f,.17f,.21f));
            Label(r,i==0?(trayTop?"Dock low":"Dock high"):i==1?(editingMode==Mode.Walk?"On foot":"Driving"):i==2?"Reset":"Done");
        }
    }
    void Disc(Vector2 p,float r,Color c)
    {
        GUI.color=c;
        GUI.DrawTexture(new Rect(p.x-r,Screen.height-p.y-r,r*2,r*2),circle);
    }
    void DrawKey(int i)
    {
        Vector2 center=Center(i),e=Extent(i);
        float alpha=cfg.items[i].alpha;
        if(editing && selected==i) Disc(center,e.x*1.04f,new Color(.3f,1,.45f,.27f));
        bool pressed=!editing && (Has(i) || (i==Use && Has(Action)));
        if(pressed || (wanted && !editing))
        {
            GUI.color=pressed?new Color(.38f,1,.52f,alpha):
                (int)(Time.unscaledTime*3)%2==0?new Color(1,0,0,alpha):new Color(.15f,.45f,1,alpha);
            var border=e+Vector2.one*(unit*.055f);
            GUI.DrawTexture(GuiRect(new Rect(center-border,border*2)),icons[i]);
        }
        GUI.color=new Color(1,1,1,alpha);
        GUI.DrawTexture(GuiRect(new Rect(center-e,e*2)),icons[i]);
        if(pressed)
        {
            if(i==Pedal)
            {
                var rect=GuiRect(new Rect(center-e,e*2));
                rect.height*=.5f;
                bool gas=previous.rightTrigger>0;
                if(!gas) rect.y+=rect.height;
                GUI.color=new Color(.35f,1,.5f,.52f*alpha);
                GUI.DrawTextureWithTexCoords(rect,icons[i],new Rect(0,gas?.5f:0,1,.5f));
            }
            else Disc(center,e.x,new Color(.28f,1,.48f,.32f*alpha));
        }
        if(i==Stick || i==Steering)
        {
            Vector2 pos=center+previous.leftStick*e.x*.5f;
            Disc(pos,e.x*.50f,new Color(.8f,.8f,.8f,.64f*alpha));
            Disc(pos,e.x*.47f,new Color(.15f,.15f,.15f,.72f*alpha));
        }
    }
    void OnGUI()
    {
        if(DeviceSettings.Open || Event.current.type!=EventType.Repaint || !circle || unit<=0 || mode==Mode.Loading) return;
        if(text==null) text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
        text.fontSize=Mathf.RoundToInt(unit*.28f);
        var color=GUI.color;
        if(mode!=Mode.Menu)
        {
            for(int i=0;i<art.Length;i++) if(Visible(i)) DrawKey(i);
            if(!editing && !Hidden)
            {
                if(mode==Mode.Walk || mode==Mode.Drive)
                {
                    var r=PauseRect;
                    for(int i=0;i<2;i++) Fill(new Rect(r.x+unit*(.31f+.3f*i),r.y+unit*.25f,unit*.16f,unit*.6f),Has(Pause)?Color.green:Color.white);
                }
                if(Splitting || Tilting)
                {
                    for(int i=0;i<2;i++)
                    {
                        Fill(Tool(i),Has((Splitting?SplitLess:TiltLeft)+i)?new Color(.1f,.57f,.26f):new Color(.045f,.055f,.06f));
                        Label(Tool(i),Splitting?(i==0?"−1":"+1"):Filling?(i==0?"Less":"Fill"):(i==0?"Tilt <":"Tilt >"));
                    }
                }
            }
            if(editing) DrawEditor();
            else if(pause && pause.IsPaused)
                for(int i=Edit;i<=Save;i++)
                {
                    var p=Center(i);
                    Disc(p,Size(i),new Color(.05f,.09f,.07f,.9f));
                    Label(new Rect(p.x-Size(i),p.y-Size(i),Size(i)*2,Size(i)*2),i==Edit?"Edit":saveLabel);
                }
        }
        if(mouseDown) Disc(pointer,unit*.09f,Color.white);
        GUI.color=color;
    }
}
