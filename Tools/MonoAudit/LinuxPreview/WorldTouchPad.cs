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
public sealed partial class WorldTouchPad : MonoBehaviour
{
    enum Mode { Menu, Loading, Walk, Drive, Phone, Work, Panel }
    const int Stick=0, PhoneKey=1, Build=2, Use=3, Inspect=4, Jump=5,
        Steering=6, CarPhone=7, Exit=8, Light=9, CameraPad=10,
        Fire=11, Aim=12, Crouch=13, Descend=14, Bag=15, CarBag=16, Punch=17,
        Save=19, TiltLeft=22, TiltRight=23, SplitLess=24, SplitMore=25, EscapeKey=26,
        Look=-2, CursorFinger=-3, Free=-1;
    const string Pref="TouchLayout.v6";
    // The supplied sheet has two rows separated at y=471.
    static readonly Rect[] art={
        new Rect(66,202,215,217),new Rect(1572,20,75,76),new Rect(141,10,90,90),
        new Rect(1243,117,91,91),new Rect(1363,288,77,77),new Rect(1478,310,109,109),
        new Rect(80,685,194,194),new Rect(1566,492,79,79),new Rect(1383,634,79,79),
        new Rect(1383,518,79,78),new Rect(1493,624,123,270),new Rect(1361,131,79,79),
        new Rect(1363,210,77,76),new Rect(1363,368,77,77),new Rect(1492,232,76,76),
        new Rect(24,13,85,85),new Rect(25,492,82,82),new Rect(266,9,94,93)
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
    float punchReady;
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
    Rect EscapeRect=>new Rect(safe.xMax-unit,safe.yMax-unit,unit,unit);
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
    void OpenBag()
    {
        if(!pack) pack=FindObjectOfType<GameplayMenu>(true);
        if(!pack || !pack.CharacterScreenEnabled) return;
        if(!pack.IsOpen) pack.Open();
        pack.SetScreen(GameplayMenu.EGameplayScreen.Character);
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
        if(i>=art.Length) return new Vector2(safe.xMin+unit*.7f,safe.yMax-unit*.7f);
        return Rect.NormalizedToPoint(safe,cfg.items[i].pos);
    }
    float Size(int i) => i>=art.Length?.59f*unit:Mathf.Min(safe.width/1672f,safe.height/821f)*art[i].width*.5f*cfg.items[i].scale;
    Vector2 Extent(int i) => new Vector2(Size(i),i==CameraPad?Size(i)*art[i].height/art[i].width:Size(i));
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
            if(c.y>471) c.y-=471;
            // Keep the entire corner available to Escape in both layouts.
            if(i==PhoneKey || i==CarPhone) c.x=1510;
            cfg.items[i]=new Placement{pos=new Vector2(c.x/1672f,1-c.y/471f),scale=1,alpha=.22f};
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
        var sheet=Resources.Load<TextAsset>("DeviceUI/Controls11");
        source.LoadImage(sheet.bytes);
        Resources.UnloadAsset(sheet);
        for(int i=0;i<art.Length;i++)
        {
            var rect=art[i];
            int w=(int)rect.width,h=(int)rect.height;
            var pixels=source.GetPixels((int)rect.x,source.height-(int)rect.yMax,w,h);
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                var uv=new Vector2((x+.5f)/w-.5f,(y+.5f)/h-.5f);
                int k=y*w+x;
                Color c=pixels[k];
                float edge=i==CameraPad?new Vector2(Mathf.Max(0,Mathf.Abs(uv.x)-.12f),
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
        if(!Application.isBatchMode && !PlayerPrefs.HasKey(SetupKey)) OpenEditor();
    }
    void SceneChanged(Scene old,Scene scene)
    {
        ResetPrompts();
        inMenu=scene.name=="Menu";
        refresh=0;
        if(editing) Persist();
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
        near=(interaction && interaction.HoveredValidInteractableObject) ||
            (inventory && inventory.Equippable is ScheduleOne.Trash.TrashBag_Equippable bag &&
             (LoadBridge.BagPrompt || bag.IsBaggingTrash || bag.IsPickingUpTrash));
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
        if(m==Mode.Drive) return i>=Steering && i<=CameraPad || i==CarBag;
        if(m==Mode.Walk) return (i>=Stick && i<=Jump && (i!=Use || editing || near)) || (i>=Fire && i<=Bag) || i==Punch;
        return m==Mode.Phone && i==PhoneKey;
    }
    void RequestSave()
    {
        if(LanBridge.Guest) {saveLabel="Host saves";labelUntil=Time.unscaledTime+3;return;}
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
            float distance=i==CameraPad?Mathf.Max(Mathf.Abs(delta.x)/extent.x,Mathf.Abs(delta.y)/extent.y):delta.magnitude/extent.x;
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
        if(EscapeRect.Contains(p)) return EscapeKey;
        if(DeviceSettings.Open || mode==Mode.Loading || (!editing && DeviceSettings.Captures(p))) return Free;
        if(!editing && (!Hidden || mode==Mode.Work))
        {
            int tool=ToolHit(p);
            if(tool!=Look) return tool;
            if(mode==Mode.Walk && p.y<safe.yMin+unit*1.7f && SelectSlot(p)) return Free;
        }

        if(mode==Mode.Menu) return DeviceSettings.Captures(p)||Has(CursorFinger)?Free:CursorFinger;
        if(!editing && pause && pause.IsPaused)
        {
            if((p-Center(Save)).magnitude<Size(Save)){RequestSave();return Free;}
        }
        int hit=Hit(p);
        if(hit==Stick || hit==Steering){origin=Center(hit);return hit;}
        // The game shares primary fire with unarmed attacks. Request a
        // normal hotbar holster first and wait for the punch controller.
        if(hit==Punch && inventory && inventory.isAnythingEquipped)
        {
            int index=inventory.EquippedSlotIndex;
            if(!inventory.HolsterEnabled || !inventory.EquippingEnabled ||
                !inventory.HotbarEnabled || index<0 || index>=10) return Free;
            ScheduleOne.GameInput.DeviceNumber=index+1;
            numberFrame=Time.frameCount;
            punchReady=Time.time+.18f;
        }
        if(hit==Inspect) toggledView=!toggledView;
        if(hit==Bag || hit==CarBag) OpenBag();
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
            case "<Gamepad>/buttonWest":case "<Keyboard>/e":return mode==Mode.Drive?Exit:Use;
            case "<Gamepad>/buttonNorth":case "<Keyboard>/tab":return mode==Mode.Drive?CarPhone:PhoneKey;
            case "<Gamepad>/buttonSouth":case "<Keyboard>/space":return mode==Mode.Drive?Free:Jump;
            case "<Gamepad>/buttonEast":case "<Keyboard>/ctrl":return Crouch;
            case "<Gamepad>/rightStickPress":case "<Keyboard>/f":return Light;
            case "<Gamepad>/dpad/up":case "<Keyboard>/v":return Inspect;
            case "<Gamepad>/rightTrigger":case "<Mouse>/leftButton":return mode==Mode.Drive?Steering:Fire;
            case "<Gamepad>/leftTrigger":case "<Mouse>/rightButton":return mode==Mode.Drive?Steering:Aim;
            default:return Free;
        }
    }
    void ResetPrompts()
    {
        foreach(var old in originals) old.Restore();
        originals.Clear();scheme=-1;interactSprite=null;
    }
    // Landscape apps fill AppsCanvas. Portrait apps already have a quarter-turn.
    // Transform the original roots so the GraphicRaycaster follows the artwork.
    Transform landscapeTarget;
    Quaternion normalTarget;
    struct AppPose
    {
        public RectTransform root;
        public Quaternion rotation;
        public Vector3 scale;
    }
    readonly System.Collections.Generic.List<AppPose> appPoses=new System.Collections.Generic.List<AppPose>(7);
    void RestorePhone()
    {
        if(landscapeTarget)
        {
            landscapeTarget.localRotation=normalTarget;
            if(phone && phone.IsOpen && phone.isHorizontal) phone.transform.localRotation=normalTarget;
        }
        foreach(var pose in appPoses)
        {
            if(!pose.root) continue;
            pose.root.localRotation=pose.rotation;
            pose.root.localScale=pose.scale;
        }
        appPoses.Clear();
        landscapeTarget=null;
    }
    void FitPhone()
    {
        if(!phone || !DeviceSettings.VerticalPhone)
        {
            if(landscapeTarget || appPoses.Count>0) RestorePhone();
            return;
        }
        if(landscapeTarget) return;
        appPoses.Clear();
        var parent=phone.transform.parent;
        if(!parent) return;
        var vertical=parent.Find("Orientation_Vertical");
        var horizontal=parent.Find("Orientation_Horizontal");
        var canvas=phone.transform.Find("phone/AppsCanvas") as RectTransform;
        if(!vertical || !horizontal || !canvas || canvas.rect.width<=0 || canvas.rect.height<=0) return;
        float fit=Mathf.Min(1,canvas.rect.height/canvas.rect.width);
        normalTarget=horizontal.localRotation;
        landscapeTarget=horizontal;
        horizontal.localRotation=vertical.localRotation;
        if(phone.IsOpen && phone.isHorizontal) phone.transform.localRotation=vertical.localRotation;
        foreach(RectTransform app in canvas)
        {
            if(Quaternion.Angle(app.localRotation,Quaternion.identity)>1) continue;
            appPoses.Add(new AppPose{root=app,rotation=app.localRotation,scale=app.localScale});
            app.localRotation=Quaternion.Euler(0,0,90);
            app.localScale*=fit;
        }
    }
    void LateUpdate()
    {
        FitPhone();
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
        if(editing) { EditorInput(); return; }
        var next=Detect();
        if(Time.frameCount>numberFrame+1) ScheduleOne.GameInput.DeviceNumber=0;
        if(next!=Mode.Walk || Hidden) toggledView=false;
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
                if(fingers[i].role!=PhoneKey && fingers[i].role!=CarPhone && fingers[i].role!=EscapeKey)
                    fingers[i]=default;
            ResetPrompts();
            mode=next;
            if(Application.isBatchMode) Debug.Log("Touch mode "+mode);

        }
        if(saving && (!saves || !saves.IsSaving))
        {
            saving=false;
            saveLabel=saves && !SaveManager.SaveError && saves.SecondsSinceLastSave<3?"Saved":"Check";
            labelUntil=Time.unscaledTime+2;
        }
        if(!saving && Time.unscaledTime>labelUntil) saveLabel="Save";
        Input.simulateMouseWithTouches=!editing && (mode==Mode.Menu ||
            (!Has(PhoneKey) && !Has(CarPhone) && !Has(EscapeKey) && (mode==Mode.Panel || mode==Mode.Work || mode==Mode.Phone)));

        if(mode!=Mode.Menu && mode!=Mode.Loading && pad==null) pad=InputSystem.AddDevice<Gamepad>();
        if(mode==Mode.Walk && !editing && saves && !saves.IsSaving && Time.timeScale>0 &&
           Time.unscaledTime>=nextSave && saves.SecondsSinceLastSave>=DeviceSettings.Interval)
        {
            nextSave=Time.unscaledTime+15; RequestSave();
        }
        bool blocked=DeviceSettings.Open || mode==Mode.Loading || (Hidden && (mode==Mode.Walk || mode==Mode.Drive));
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
                if(r==EscapeKey)
                {

                    if(t.began) DeviceSettings.CloseOverlay();
                    continue;
                }
                if(blocked) { f.role=Free; continue; }
                else if(r==Stick || r==Steering)
                {
                    var motion=Vector2.ClampMagnitude((p-origin)/(Size(r)*.78f),1);
                    if(r==Stick && motion.magnitude>.94f)
                        state=state.WithButton(GamepadButton.LeftStick);
                    if(r==Steering)
                    {
                        state.rightTrigger=Mathf.Max(0,motion.y);
                        state.leftTrigger=Mathf.Max(0,-motion.y);
                        motion.y=0;
                    }
                    state.leftStick=motion;
                }
                else if(r==TiltLeft || r==TiltRight)
                {
                    if(mode!=Mode.Work || !Tilting) continue;
                    float direction=r==TiltLeft?-1:1;
                    if(Filling) state.rightStick=new Vector2(direction,0);
                    else tilt+=direction;
                }
                else if(r==Fire || (r==Punch && inventory && !inventory.isAnythingEquipped && Time.time>=punchReady)) state.rightTrigger=1;
                else if(r==Build)
                {
                    pointing=true;
                    pos=new Vector2(Screen.width*.5f,Screen.height*.5f);
                }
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
                else if(r==Crouch || (r==Descend && (!movement || !movement.IsOnLadder))) state=state.WithButton(GamepadButton.East);
                else if(r==Aim) state.leftTrigger=1;
                else if(r==CameraPad) state.rightStick.y=p.y>Center(r).y?1:-1;
                else if(r==Use || r==Exit) state=state.WithButton(GamepadButton.West);
                else if(r==PhoneKey || r==CarPhone) state=state.WithButton(GamepadButton.North);
                else if(r==Light) state=state.WithButton(GamepadButton.RightStick);
                else if(r==Jump) state=state.WithButton(GamepadButton.South);
                f.last=p;
            }
        }
        if(Has(Descend) && movement && movement.IsOnLadder) state.leftStick.y=-1;
        if(editing || blocked) { state=default;pointing=false; }
        ScheduleOne.GameInput.DeviceView=mode==Mode.Walk && !editing && toggledView;
        SetTilt(Mathf.Clamp(tilt,-1,1));
        SendEscape(Has(EscapeKey));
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
        RestorePhone();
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
            if(i==CameraPad)
            {
                var rect=GuiRect(new Rect(center-e,e*2));
                rect.height*=.5f;
                bool up=previous.rightStick.y>0;
                if(!up) rect.y+=rect.height;
                GUI.color=new Color(.35f,1,.5f,.52f*alpha);
                GUI.DrawTextureWithTexCoords(rect,icons[i],new Rect(0,up?.5f:0,1,.5f));
            }
            else Disc(center,e.x,new Color(.28f,1,.48f,.32f*alpha));
        }
        if(i==Stick || i==Steering)
        {
            var direction=previous.leftStick;
            if(i==Steering) direction.y=previous.rightTrigger-previous.leftTrigger;
            Vector2 pos=center+direction*e.x*.5f;
            Disc(pos,e.x*.50f,new Color(.8f,.8f,.8f,.64f*alpha));
            Disc(pos,e.x*.47f,new Color(.15f,.15f,.15f,.72f*alpha));
        }
    }
    void OnGUI()
    {
        if(Event.current.type!=EventType.Repaint || !circle || unit<=0) return;
        if(text==null) text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Normal,padding=new RectOffset()};
        text.fontSize=Mathf.RoundToInt(unit*.28f);
        var color=GUI.color;
        if(editing) { DrawEditor();GUI.color=color;return; }
        if(mode!=Mode.Menu && !DeviceSettings.Open && mode!=Mode.Loading)
        {
            for(int i=0;i<art.Length;i++) if(Visible(i)) DrawKey(i);
            if(!editing && (!Hidden || mode==Mode.Work && scheme==0))
            {
                if(Splitting || Tilting)
                {
                    for(int i=0;i<2;i++)
                    {
                        Fill(Tool(i),Has((Splitting?SplitLess:TiltLeft)+i)?new Color(.1f,.57f,.26f):new Color(.045f,.055f,.06f));
                        Label(Tool(i),Splitting?(i==0?"−1":"+1"):Filling?(i==0?"Less":"Fill"):(i==0?"Tilt <":"Tilt >"));
                    }
                }
            }
            if(pause && pause.IsPaused)
            {
                var p=Center(Save);
                Disc(p,Size(Save),new Color(.05f,.09f,.07f,.9f));
                Label(new Rect(p.x-Size(Save),p.y-Size(Save),Size(Save)*2,Size(Save)*2),saveLabel);
            }
        }
        if(mouseDown && !Has(Build)) Disc(pointer,unit*.09f,Color.white);
        var cross=EscapeRect;
        var matrix=GUI.matrix;
        GUIUtility.RotateAroundPivot(45,GuiRect(cross).center);
        var ink=Has(EscapeKey)?Color.green:new Color(1,1,1,.48f);
        // Keep the full EscapeRect for touch input.
        float length=.52f*unit, stroke=.095f*unit;
        Fill(new Rect(cross.center.x-length/2,cross.center.y-stroke/2,length,stroke),ink);
        Fill(new Rect(cross.center.x-stroke/2,cross.center.y-length/2,stroke,length),ink);
        GUI.matrix=matrix;

        GUI.color=color;
    }
}
