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
using TouchHistory = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchSupport = UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;

// Contacts own their action until release. A swipe crossing a button never presses it.
public sealed class WorldTouchPad : MonoBehaviour
{
    enum Mode { Menu, Loading, Walk, Drive, Phone, Work, Panel }
    const int Stick=0, PhoneKey=1, Light=2, Use=3, Inspect=4, Jump=5,
        Steering=6, CarPhone=7, Exit=8, Brake=9, Pedal=10,
        Punch=11, Aim=12, Crouch=13, Drop=14, Bag=15, CarBag=16, CarAim=17,
        Edit=18, Save=19, Pause=21, TiltLeft=22, TiltRight=23, SplitLess=24, SplitMore=25, EscapeKey=26,
        Look=-2, CursorFinger=-3, Free=-1;
    const string Pref="TouchLayout.v5";
    static readonly Rect[] art={
        new Rect(95,268,165,161),new Rect(1568,27,73,73),new Rect(136,24,79,77),
        new Rect(1470,267,82,80),new Rect(1309,296,73,73),new Rect(1460,314,113,109),
        new Rect(91,703,181,174),new Rect(1568,501,73,72),new Rect(1380,641,81,79),
        new Rect(1380,517,81,79),new Rect(1497,638,118,258),new Rect(1359,182,77,76),
        new Rect(1359,273,77,75),new Rect(1359,366,77,75),new Rect(1477,234,69,69),
        new Rect(28,23,81,79),new Rect(27,498,77,77),new Rect(1380,756,81,79)
    };
    // Top-left coordinates within each 1672 by 471 layout.
    static readonly Vector2[] centers={
        new Vector2(180,354),new Vector2(1605,58),new Vector2(188,58),new Vector2(1580,184),
        new Vector2(1345,332),new Vector2(1473,382),new Vector2(180,316),new Vector2(1489,70),
        new Vector2(1377,207),new Vector2(1377,76),new Vector2(1502,290),new Vector2(1338,158),
        new Vector2(1344,249),new Vector2(1345,413),new Vector2(1457,281),new Vector2(72,58),
        new Vector2(67,64),new Vector2(1377,330)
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
    struct Finger { public int id,role; public Vector2 last,offset;  }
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
    Rect PauseRect=>new Rect(safe.xMax-unit*(mode==Mode.Drive?1.1f:2.55f),safe.yMax-unit*1.1f,unit*1.1f,unit*1.1f);
    Rect EscapeRect
    {
        get
        {
            var r=PauseRect;
            // In the car the phone occupies the space to the left of Pause.
            if(mode==Mode.Drive) r.y-=r.height;
            else r.x-=r.width;
            return r;
        }
    }
    Rect Tool(int n)=>new Rect(safe.xMax-unit*(3.28f-1.54f*n),safe.yMin+unit*.55f,unit*1.42f,unit);
    bool Splitting=>items && items.IsCurrentlyDragging && !items.IsDraggingCash && items.draggedSlot &&
        items.tempIcon && items.draggedSlot.assignedSlot!=null && items.draggedSlot.assignedSlot.Quantity>1;
    bool Filling=>tasks && tasks.CurrentTask is FillWaterContainer;
    bool Tilting=>tasks && tasks.IsTaskActive && (Filling ||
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
    Keyboard escapeKeyboard;
    bool escapeDown;
    // Escape is bound to PrimaryExit and UIBack. Gamepad East also toggles crouch.
    void SendEscape(bool down)
    {
        if(down==escapeDown) return;
        if(down && (escapeKeyboard==null || !escapeKeyboard.added))
            escapeKeyboard=InputSystem.AddDevice<Keyboard>();
        if(escapeKeyboard!=null && escapeKeyboard.added)
            InputSystem.QueueStateEvent(escapeKeyboard,down?new KeyboardState(Key.Escape):default(KeyboardState));
        escapeDown=down;
    }
    GamepadState previous;
    Texture2D circle;
    GUIStyle text;
    readonly Texture2D[] icons=new Texture2D[art.Length];
    PlayerInventory inventory;
    ScheduleOne.Cutscenes.IntroManager intro;
    ScheduleOne.CharacterCreator.CharacterCreator creator;
    float nextSave;
    GameplayMenu pack;
    ItemSlotUI pending;
    float confirmUntil;
    void OpenBag()
    {
        if(!pack) pack=FindObjectOfType<GameplayMenu>(true);
        if(!pack || !pack.CharacterScreenEnabled) return;
        if(!pack.IsOpen) pack.Open();
        pack.SetScreen(GameplayMenu.EGameplayScreen.Character);
    }
    void DropSelected()
    {
        if(!inventory || inventory.SlotUIs==null || !items || items.IsCurrentlyDragging || inventory.equippedSlot==null ||
           inventory.equippedSlot==inventory.cashSlot || inventory.equippedSlot.IsRemovalLocked ||
           inventory.equippedSlot.Quantity<=0) return;
        foreach(var slot in inventory.SlotUIs)
        {
            if(!slot || slot.assignedSlot!=inventory.equippedSlot) continue;
            if(pending==slot && Time.unscaledTime<confirmUntil)
            {
                pending=null;
                items.ControllerHighlightSlot(slot);
                items.ControllerGrabAllSlot();
                if(items.draggedSlot==slot) items.ControllerDiscardSlot();
                items.ControllerStopHighlightSlot(slot);
            }
            else {pending=slot;confirmUntil=Time.unscaledTime+2;}
            return;
        }
    }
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
    public Vector2 EscapeCenter => EscapeRect.center;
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
    float Size(int i) => i>=art.Length?.59f*unit:Mathf.Min(safe.width/1672f,safe.height/821f)*art[i].width*.5f*cfg.items[i].scale;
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
            var c=centers[i];
            cfg.items[i]=new Placement{pos=new Vector2(c.x/1672f,1-c.y/471f),scale=1,alpha=1f};
            cfg.items[i].pos=Rect.PointToNormalized(safe,Clamp(Center(i),i));
        }
    }
    void Persist()
    {
        PlayerPrefs.SetString(Pref,JsonUtility.ToJson(cfg));
        PlayerPrefs.Save();
    }
    void LoadIcons()
    {
        var source=new Texture2D(2,2,TextureFormat.RGBA32,false);
        source.LoadImage(Resources.Load<TextAsset>("DeviceUI/Controls8").bytes);
        for(int i=0;i<art.Length;i++)
        {
            var rect=art[i];
            int w=(int)rect.width,h=(int)rect.height;
            if(i==Use || i==Inspect || i==Jump)
                source.LoadImage(Resources.Load<TextAsset>("DeviceUI/"+(i==Use?"Hand8":i==Inspect?"Guide8":"Controls8")).bytes);
            var pixels=source.GetPixels((int)rect.x,source.height-(int)rect.yMax,w,h);
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                var uv=new Vector2((x+.5f)/w-.5f,(y+.5f)/h-.5f);
                int k=y*w+x;
                Color c=pixels[k];
                float edge=i==Pedal?new Vector2(Mathf.Max(0,Mathf.Abs(uv.x)-.12f),
                    Mathf.Max(0,Mathf.Abs(uv.y)-.33f)*h/w).magnitude/.38f:uv.magnitude*2;
                float alpha=Mathf.Clamp01((1-edge)*70);
                if(c.maxColorComponent<.35f) c=new Color(.014f,.04f,.022f);
                if(edge>.944f) c=new Color(.02f,.95f,.21f);
                if((i==Stick || i==Steering) && edge<.55f) c=new Color(.014f,.04f,.022f);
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
        TouchSupport.Enable();

        circle=new Texture2D(96,96,TextureFormat.RGBA32,false);
        for(int y=0;y<96;y++) for(int x=0;x<96;x++)
            circle.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(47.5f-new Vector2(x-47.5f,y-47.5f).magnitude)));
        circle.Apply(false,true);
        SceneManager.activeSceneChanged+=SceneChanged;
        SceneChanged(default,SceneManager.GetActiveScene());
    }
    void SceneChanged(Scene old,Scene scene)
    {
        ResetPrompts();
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
        near=interaction && interaction.HoveredValidInteractableObject;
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
        if(m==Mode.Drive) return i>=Steering && i<=Pedal || i==CarBag || i==CarAim;
        if(m==Mode.Walk) return (i>=Stick && i<=Jump && (i!=Use || editing || near)) || (i>=Punch && i<=Bag);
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
        if(!editing && (!Hidden || mode==Mode.Work))
        {
            if(mode!=Mode.Menu && EscapeRect.Contains(p)) return EscapeKey;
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
        int hit=Hit(p);
        if(editing)
        {
            if(hit>=0) selected=hit;
            return hit;
        }
        if(hit==Stick || hit==Steering){origin=Center(hit);return hit;}
        if(hit==Inspect && !DeviceSettings.HoldView) toggledView=!toggledView;
        if(hit==Bag || hit==CarBag) OpenBag();
        if(hit==Drop) DropSelected();
        if(hit>=0) return hit;
        if(mode==Mode.Phone || mode==Mode.Work || mode==Mode.Panel) return Has(CursorFinger)?Free:CursorFinger;

        return Has(Look)?Free:Look;
    }
    // DefaultInputActions binds UI clicks to both every touch and the mouse.
    // Forward only the cursor contact to uGUI. A tilt or split contact must
    // never click the surface underneath it or cancel the current drag.
    InputSystemUIInputModule routed;
    static void RouteMouse(InputActionReference reference)
    {
        var action=reference?.action;
        if(action==null) return;
        var bindings=action.bindings;
        for(int i=0;i<bindings.Count;i++)
            if(bindings[i].effectivePath?.StartsWith("<Touchscreen>/",System.StringComparison.OrdinalIgnoreCase)==true)
                action.ApplyBindingOverride(i,string.Empty);
    }
    void RouteUI()
    {
        var events=EventSystem.current;
        if(!events || (routed && routed==events.currentInputModule)) return;
        routed=events.currentInputModule as InputSystemUIInputModule;
        if(!routed) return;
        RouteMouse(routed.point);
        RouteMouse(routed.leftClick);
    }

    // Task.UpdateDraggablePhysics reads MotionAxis.x in FixedUpdate. Sending
    // a gamepad here switches PlayerInput away from the held mouse button.
    float tiltAxis, priorAxis;
    void SetTilt(float value)
    {
        ref var axis=ref ScheduleOne.GameInput.MotionAxis.x;
        if(tiltAxis!=0 && axis==tiltAxis) axis=priorAxis;
        tiltAxis=value;
        if(value==0) return;
        priorAxis=axis;
        axis=value;
    }
    void FixedUpdate()
    {
        if(tiltAxis!=0) SetTilt(mode==Mode.Work && Tilting && !Filling ? tiltAxis : 0);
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
        ScheduleOne.GameInput.DevicePointerPosition=mouseDown && down?pointer:pos;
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
    // Snapshot the shared prompt definitions once. Restore them on scheme changes
    // so using touch never permanently replaces keyboard or controller bindings.
    class Glyph
    {
        public ScheduleOne.UI.Input.InputPromptsBindingData binding;
        public Sprite sprite,variation;
        public string label;
        public Color color;
        public bool backdrop;
        public float multiplier;
        public ScheduleOne.UI.Input.InputPromptsBindingData.ESpriteSettingType type;
        public void Restore()
        {
            if(!binding) return;
            binding.Sprite=sprite;binding.SpriteVariation=variation;
            binding.SpriteColor=color;binding.SpriteLabel=label;binding.SpriteLabelSettingType=type;
            binding.EnableSpriteBackdrop=backdrop;binding.SpritePixelMultiplier=multiplier;
        }
    }
    readonly System.Collections.Generic.List<Glyph> originals=new System.Collections.Generic.List<Glyph>();
    readonly Sprite[] sprites=new Sprite[art.Length];
    int scheme=-1;
    Gamepad recognizedPad;
    int padFamily;
    static readonly Vector2 glyphSize=new Vector2(32,32);
    InteractionCanvas canvas;
    Sprite interactSprite;
    int Source()
    {
        if(Keyboard.current!=null && Keyboard.current!=escapeKeyboard && Keyboard.current.anyKey.wasPressedThisFrame) return 3;
        if((!Hidden || mode==Mode.Work) && Touchscreen.current!=null && Touchscreen.current.primaryTouch.press.isPressed) return 0;
        var current=Gamepad.current;
        if(current!=null && current!=pad && (Hidden || scheme<0 || current.wasUpdatedThisFrame &&
           (current.buttonSouth.isPressed || current.buttonWest.isPressed || current.buttonNorth.isPressed ||
            current.buttonEast.isPressed || current.leftStick.ReadValue().sqrMagnitude>.04f ||
            current.rightStick.ReadValue().sqrMagnitude>.04f || current.rightTrigger.isPressed || current.leftTrigger.isPressed)))
        {
            if(recognizedPad==current) return padFamily;
            recognizedPad=current;
            string product=current.description.product??current.displayName??"";
            return padFamily=current is UnityEngine.InputSystem.DualShock.DualShockGamepad ||
                product.IndexOf("Dual",System.StringComparison.OrdinalIgnoreCase)>=0 ||
                product.IndexOf("PlayStation",System.StringComparison.OrdinalIgnoreCase)>=0?2:1;
        }
        return scheme<0?0:scheme;
    }
    int MobileKey(string path)
    {
        if(mode==Mode.Work)
        {
            switch(path)
            {
                case "<Gamepad>/leftStick/x":case "<Keyboard>/a":case "<Keyboard>/d":return Stick;
                case "<Mouse>/leftButton":case "<Gamepad>/rightTrigger":return Use;
                default:return Free;
            }
        }
        switch(path)
        {
            case "<Gamepad>/buttonWest":case "<Keyboard>/e":return Use;
            case "<Gamepad>/buttonNorth":case "<Keyboard>/tab":return PhoneKey;
            case "<Gamepad>/buttonSouth":case "<Keyboard>/space":return mode==Mode.Drive?Brake:Jump;
            case "<Gamepad>/buttonEast":case "<Keyboard>/ctrl":return Crouch;
            case "<Gamepad>/rightStickPress":case "<Keyboard>/f":return Light;
            case "<Gamepad>/dpad/up":case "<Keyboard>/v":return Inspect;
            case "<Gamepad>/rightTrigger":case "<Mouse>/leftButton":return mode==Mode.Drive?Pedal:Punch;
            case "<Gamepad>/leftTrigger":case "<Mouse>/rightButton":return mode==Mode.Drive?Pedal:Aim;
            default:return Free;
        }
    }
    void ResetPrompts()
    {
        foreach(var old in originals) old.Restore();
        originals.Clear();scheme=-1;interactSprite=null;
    }
    void LateUpdate()
    {
        if(inMenu || mode==Mode.Loading) return;
        int next=Source();
        if(next!=scheme)
        {
            ResetPrompts();
            scheme=next;
            var bindings=Resources.FindObjectsOfTypeAll<ScheduleOne.UI.Input.InputPromptsBindingData>();
            var platform=next==2?ScheduleOne.UI.Input.EPlatformType.PlayStation:ScheduleOne.UI.Input.EPlatformType.Xbox;
            var map=new System.Collections.Generic.Dictionary<string,Sprite>();
            if(next==1 || next==2)
                foreach(var b in bindings)
                    if(b.PlatformType==platform && b.ControlPath!=null && b.Sprite) map[b.ControlPath]=b.Sprite;
            foreach(var b in bindings)
            {
                if(b.ControlPath==null || next==3) continue;
                Sprite icon=null;
                if(next==0)
                {
                    int key=MobileKey(b.ControlPath);
                    if(key<0) continue;
                    if(!sprites[key]) sprites[key]=Sprite.Create(icons[key],new Rect(0,0,icons[key].width,icons[key].height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                    icon=sprites[key];
                }
                else map.TryGetValue(b.ControlPath,out icon);
                if(!icon) continue;
                originals.Add(new Glyph{binding=b,sprite=b.Sprite,variation=b.SpriteVariation,label=b.SpriteLabel,
                    color=b.SpriteColor,type=b.SpriteLabelSettingType,backdrop=b.EnableSpriteBackdrop,multiplier=b.SpritePixelMultiplier});
                b.Sprite=b.SpriteVariation=icon;
                b.SpriteColor=Color.white;
                b.SpriteLabelSettingType=ScheduleOne.UI.Input.InputPromptsBindingData.ESpriteSettingType.Custom;
                b.SpriteLabel="";b.SpritePixelMultiplier=1;b.EnableSpriteBackdrop=false;
                if(b.ControlPath=="<Gamepad>/buttonWest" || b.ControlPath=="<Keyboard>/e") interactSprite=icon;
            }
            if(next==0) interactSprite=sprites[Use];
            if(next==1 || next==2) interactSprite=Resources.Load<Sprite>("DeviceUI/"+(next==2?"PlayStation_Square":"Xbox_X"));
        }
        if(!near || !interactSprite || (mode!=Mode.Walk && mode!=Mode.Drive)) return;
        if(!canvas) canvas=FindObjectOfType<InteractionCanvas>(true);
        if(canvas && canvas.Icon && canvas.Icon.sprite!=interactSprite)
            canvas.SetIcon(interactSprite,Color.white,"",1,glyphSize,false);
    }
    void Update()
    {
        Layout();
        var next=Detect();
        if(Time.frameCount>numberFrame+1) ScheduleOne.GameInput.DeviceNumber=0;
        if(next!=Mode.Walk || Hidden || DeviceSettings.HoldView) toggledView=false;
#if UNITY_IOS && !UNITY_EDITOR
        bool alarm=(wanted || DeviceFeedback.PoliceAlert) && next!=Mode.Menu && next!=Mode.Loading;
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
                if(fingers[i].role!=PhoneKey && fingers[i].role!=Pause && fingers[i].role!=EscapeKey)
                    fingers[i]=default;
            ResetPrompts();
            pending=null;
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
            (!Has(PhoneKey) && !Has(EscapeKey) && (mode==Mode.Panel || mode==Mode.Work || mode==Mode.Phone)));
        if(mode==Mode.Loading) return;
        if(mode!=Mode.Menu && pad==null) pad=InputSystem.AddDevice<Gamepad>();
        if(mode==Mode.Walk && !editing && saves && !saves.IsSaving && Time.timeScale>0 &&
           Time.unscaledTime>=nextSave && saves.SecondsSinceLastSave>=DeviceSettings.Interval)
        {
            nextSave=Time.unscaledTime+15; RequestSave();
        }
        if(DeviceSettings.Open || (Hidden && (mode==Mode.Walk || mode==Mode.Drive))) { Release();return; }
        RouteUI();
        var state=new GamepadState();
        float tilt=0;
        bool pointing=false;
        Vector2 pos=pointer;
        if(Touchscreen.current!=null && unit>0 && (Application.isFocused || Application.isBatchMode))
        {
            // EnhancedTouch presents a begin even if move and end arrived in
            // the same frame. Retire old owners before assigning new fingers.
            var touches=TouchHistory.activeTouches;
            int active=0;
            for(int i=0;i<touches.Count;i++)
            {
                var t=touches[i];
                int slot=t.finger.index;
                if(slot>=fingers.Length || t.screen!=Touchscreen.current) continue;
                if(!t.inProgress)
                {
                    if(fingers[slot].id==t.touchId && fingers[slot].role==CursorFinger)
                        pos=t.screenPosition;
                    continue;
                }
                if(fingers[slot].id==t.touchId && !t.began) active|=1<<slot;
            }
            for(int i=0;i<fingers.Length;i++) if((active & (1<<i))==0) fingers[i]=default;
            for(int i=0;i<touches.Count;i++)
            {
                var t=touches[i];
                int j=t.finger.index;
                if(!t.inProgress || j>=fingers.Length || t.screen!=Touchscreen.current) continue;
                ref var f=ref fingers[j];
                var p=t.screenPosition;
                if(t.began)
                {
                    int role=Begin(p);
                    f=new Finger{id=t.touchId,role=role,last=p,offset=role>=0 && role<art.Length?Center(role)-p:Vector2.zero};
                    if(!editing && role==CursorFinger && mouseDown) MouseEvent(pos,false);
                }
                else if(f.id!=t.touchId) continue;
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
                    if(mode!=Mode.Work || !Tilting) continue;
                    float direction=r==TiltLeft?-1:1;
                    if(Filling) state.rightStick=new Vector2(direction,0);
                    else tilt+=direction;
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
                else if(r==Crouch) state=state.WithButton(GamepadButton.East);
                else if(r==Aim || r==CarAim) state.leftTrigger=1;
                else if(r==Pedal)
                {
                    if(p.y>Center(r).y) state.rightTrigger=1;
                    else state.leftTrigger=1;
                }
                else if(r==Pause) state=state.WithButton(GamepadButton.Start);

                else if(r>=0 && r<bindings.Length && Visible(r))
                {
                    if(r!=Inspect) state=state.WithButton(bindings[r]);
                }
                f.last=p;
            }
        }
        if(editing) { state=default;pointing=false; }
        ScheduleOne.GameInput.DeviceView=mode==Mode.Walk && !editing && (toggledView || (DeviceSettings.HoldView && Has(Inspect)));
        SetTilt(Mathf.Clamp(tilt,-1,1));
        SendEscape(!editing && Has(EscapeKey));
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
        SetTilt(0);
        SendEscape(false);
        Send(default);
        MouseEvent(pointer,false);
    }
    void OnApplicationFocus(bool focus) { if(!focus) Release(); }
    void OnApplicationPause(bool paused) { if(paused) { Release(); if(editing) Persist(); } }
    void OnApplicationQuit() { quitting=true; }
    void OnDestroy()
    {
        SceneManager.activeSceneChanged-=SceneChanged;
        SetTilt(0);
        ScheduleOne.GameInput.DevicePointerDown=false;
        TouchSupport.Disable();
        Input.simulateMouseWithTouches=oldMouse;
        if(!quitting && Application.isPlaying)
        {
            if(pad!=null && pad.added) InputSystem.RemoveDevice(pad);
            if(escapeKeyboard!=null && escapeKeyboard.added) InputSystem.RemoveDevice(escapeKeyboard);
            if(mouse!=null && mouse.added) InputSystem.RemoveDevice(mouse);
        }
        ResetPrompts();
        foreach(var sprite in sprites) if(sprite) Destroy(sprite);
        foreach(var icon in icons) if(icon) Destroy(icon);
        if(circle) Destroy(circle);
    }

    bool trayTop;
    Rect Tray => new Rect(safe.xMin+.06f*safe.width,trayTop?safe.yMax-2.42f*unit:safe.yMin+.12f*unit,safe.width*.88f,2.3f*unit);
    Rect Cell(int column,int row)
    {
        var t=Tray;
        float width=t.width/(row==0?2:4);
        return new Rect(t.x+width*column,t.y+row*t.height*.65f,width,t.height*(row==0?.65f:.35f));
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
        Fill(Tray,new Color(.055f,.055f,.055f));
        for(int i=0;i<2;i++)
        {
            var r=Cell(i,0);
            Fill(r,new Color(.18f,.18f,.18f));
            Label(new Rect(r.x,r.y+.71f*unit,r.width,.55f*unit),i==0?"Size":"Opacity");
            var track=new Rect(r.x+.2f*unit,r.y+.42f*unit,r.width-.4f*unit,.09f*unit);
            Fill(track,new Color(.14f,.14f,.14f));
            track.width*=i==0?Mathf.InverseLerp(.6f,selected==Pedal?1.4f:1.65f,cfg.items[selected].scale):
                Mathf.InverseLerp(.15f,1,cfg.items[selected].alpha);
            Fill(track,Color.gray);
            Fill(new Rect(track.xMax-.053f*unit,track.center.y-.16f*unit,.106f*unit,.32f*unit),Color.white);
        }
        for(int i=0;i<4;i++)
        {
            var r=Cell(i,1);
            r.xMin+=3;r.xMax-=3;r.yMin+=3;r.yMax-=3;
            GUI.color=Color.white;
            DeviceDashboard.Box(GuiRect(r),i==3?.88f:.44f,.07f*unit);
            text.normal.textColor=i==3?Color.black:Color.white;
            Label(r,i==0?(trayTop?"Dock low":"Dock high"):i==1?(editingMode==Mode.Walk?"On foot":"Driving"):i==2?"Reset":"Done");
            text.normal.textColor=Color.white;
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
        bool pressed=!editing && (Has(i));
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
        if(text==null) text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Normal,padding=new RectOffset()};
        text.fontSize=Mathf.RoundToInt(unit*.28f);
        var color=GUI.color;
        if(mode!=Mode.Menu)
        {
            for(int i=0;i<art.Length;i++) if(Visible(i)) DrawKey(i);
            if(!editing && (!Hidden || mode==Mode.Work && scheme==0))
            {
                if(mode==Mode.Walk || mode==Mode.Drive)
                {
                    var r=PauseRect;
                    for(int i=0;i<2;i++) Fill(new Rect(r.x+unit*(.31f+.3f*i),r.y+unit*.25f,unit*.16f,unit*.6f),Has(Pause)?Color.green:Color.white);
                }
                var cross=EscapeRect;
                var matrix=GUI.matrix;
                GUIUtility.RotateAroundPivot(45,GuiRect(cross).center);
                var ink=Has(EscapeKey)?Color.green:Color.white;
                Fill(new Rect(cross.center.x-.4f*unit,cross.center.y-.075f*unit,.8f*unit,.15f*unit),ink);
                Fill(new Rect(cross.center.x-.075f*unit,cross.center.y-.4f*unit,.15f*unit,.8f*unit),ink);
                GUI.matrix=matrix;
                if(Splitting || Tilting)
                {
                    for(int i=0;i<2;i++)
                    {
                        Fill(Tool(i),Has((Splitting?SplitLess:TiltLeft)+i)?new Color(.1f,.57f,.26f):new Color(.045f,.055f,.06f));
                        Label(Tool(i),Splitting?(i==0?"−1":"+1"):Filling?(i==0?"Less":"Fill"):(i==0?"Tilt <":"Tilt >"));
                    }
                }
            }
            if(pending && Time.unscaledTime<confirmUntil && mode==Mode.Walk && !editing)
                Label(new Rect(safe.center.x-2.5f*unit,safe.yMin+1.5f*unit,5*unit,unit),"Tap again to discard stack");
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
