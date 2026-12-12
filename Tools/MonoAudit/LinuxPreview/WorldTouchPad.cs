using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// Drive the game's existing Gamepad action map, including the menu and vehicle bindings.
public sealed class WorldTouchPad : MonoBehaviour
{
    Gamepad pad;
    GamepadState previous;
    Texture2D circle;
    GUIStyle text;
    bool hidden, oldMouse;
    Rect safe;
    float unit;
    int leftId = -1, rightId = -1;
    public Vector2 MoveCenter => Point(1.7f,1.7f);
    public Vector2 LookCenter => Point(-4.65f,1.7f);
    public float Radius => unit * 1.16f;
    Vector2 Point(float x,float y) => new Vector2((x<0?safe.xMax:safe.xMin)+x*unit,
        (y<0?safe.yMax:safe.yMin)+y*unit);
    struct Key
    {
        public float x,y;
        public string label;
        public GamepadButton button;
        public Key(float x,float y,string label,GamepadButton button)
        { this.x=x; this.y=y; this.label=label; this.button=button; }
    }
    readonly Key[] keys = {
        new Key(-1.72f,.68f,"A",GamepadButton.South), new Key(-.68f,1.72f,"B",GamepadButton.East),
        new Key(-2.76f,1.72f,"X",GamepadButton.West), new Key(-1.72f,2.76f,"Y",GamepadButton.North),
        new Key(-.68f,-.68f,"II",GamepadButton.Start),
        new Key(1.72f,3.8f,"Run",GamepadButton.LeftStick),
        new Key(-4.65f,3.8f,"R3",GamepadButton.RightStick),
        new Key(.68f,-2.1f,"LT",GamepadButton.LeftTrigger), new Key(-.68f,-2.1f,"RT",GamepadButton.RightTrigger),
        new Key(2.06f,-2.1f,"LB",GamepadButton.LeftShoulder), new Key(-2.06f,-2.1f,"RB",GamepadButton.RightShoulder),
        new Key(4.65f,2.76f,"U",GamepadButton.DpadUp), new Key(4.65f,.68f,"D",GamepadButton.DpadDown),
        new Key(3.61f,1.72f,"L",GamepadButton.DpadLeft), new Key(5.69f,1.72f,"R",GamepadButton.DpadRight)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if(Gamepad.current==null) Create();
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

    void Awake()
    {
        oldMouse=Input.simulateMouseWithTouches;
        pad=InputSystem.AddDevice<Gamepad>();
        circle=new Texture2D(96,96,TextureFormat.RGBA32,false);
        for(int y=0;y<96;y++) for(int x=0;x<96;x++)
        {
            float r=new Vector2(x-47.5f,y-47.5f).magnitude;
            circle.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(47.5f-r)));
        }
        circle.Apply(false,true);
        Layout();
    }

    void Layout()
    {
        safe=Screen.safeArea;
        if(safe.width<=0 || safe.height<=0) safe=new Rect(0,0,Screen.width,Screen.height);
        unit=Mathf.Min(safe.width/15f,safe.height/8.5f);
    }

    void Update()
    {
        Layout();
        var screen=Touchscreen.current;
        var state=new GamepadState();
        bool left=false,right=false;
        if(screen!=null && unit>0 && (Application.isFocused || Application.isBatchMode))
        foreach(var contact in screen.touches)
        {
            if(!contact.press.isPressed) continue;
            int id=contact.touchId.ReadValue();
            Vector2 p=contact.position.ReadValue();
            bool began=contact.phase.ReadValue()==TouchPhase.Began;
            if(began && (p-Point(.68f,-.68f)).magnitude<.58f*unit)
            {
                hidden=!hidden;
                continue;
            }
            if(hidden) continue;
            if(began && leftId<0 && (p-MoveCenter).magnitude<=Radius) leftId=id;
            else if(began && rightId<0 && (p-LookCenter).magnitude<=Radius) rightId=id;
            if(id==leftId)
            {
                left=true;
                state.leftStick=Vector2.ClampMagnitude((p-MoveCenter)/(.8f*Radius),1);
            }
            else if(id==rightId)
            {
                right=true;
                state.rightStick=Vector2.ClampMagnitude((p-LookCenter)/(.8f*Radius),1);
            }
            else foreach(var key in keys)
            {
                if((p-Point(key.x,key.y)).magnitude>.52f*unit) continue;
                if(key.button==GamepadButton.LeftTrigger) state.leftTrigger=1;
                else if(key.button==GamepadButton.RightTrigger) state.rightTrigger=1;
                else state=state.WithButton(key.button);
                break;
            }
        }
        if(!left) leftId=-1;
        if(!right) rightId=-1;
        Input.simulateMouseWithTouches=hidden && oldMouse;
        Send(state);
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

    void OnApplicationFocus(bool focus)
    {
        if(focus) return;
        leftId=rightId=-1;
        Send(default);
    }

    bool quitting;
    void OnApplicationQuit() { quitting=true; }
    void OnDestroy()
    {
        Input.simulateMouseWithTouches=oldMouse;
        // Removing the pad broadcasts a controls change to already destroyed UI at shutdown.
        if(!quitting && Application.isPlaying && pad!=null && pad.added) InputSystem.RemoveDevice(pad);
        if(circle) Destroy(circle);
    }

    void Draw(Vector2 point,float radius,string label,bool active)
    {
        var rect=new Rect(point.x-radius,Screen.height-point.y-radius,2*radius,2*radius);
        GUI.color=new Color(1,1,1,active?.85f:.38f);
        GUI.DrawTexture(rect,circle);
        rect.xMin+=2; rect.xMax-=2; rect.yMin+=2; rect.yMax-=2;
        GUI.color=active?new Color(.06f,.48f,.44f,.92f):new Color(.04f,.065f,.08f,.75f);
        GUI.DrawTexture(rect,circle);
        GUI.color=Color.white;
        if(label!=null) GUI.Label(rect,label,text);
    }

    void OnGUI()
    {
        if(Event.current.type!=EventType.Repaint || !circle || unit<=0) return;
        if(text==null) text=new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
            fontStyle=FontStyle.Bold, padding=new RectOffset() };
        text.normal.textColor=Color.white;
        text.fontSize=Mathf.Max(10,Mathf.RoundToInt(unit*.32f));
        var color=GUI.color;
        Draw(Point(.68f,-.68f),.49f*unit,hidden?"Pad":"Hide",false);
        if(!hidden)
        {
            Draw(MoveCenter,Radius,null,false);
            Draw(LookCenter,Radius,null,false);
            Draw(MoveCenter+previous.leftStick*Radius*.57f,Radius*.43f,null,leftId>=0);
            Draw(LookCenter+previous.rightStick*Radius*.57f,Radius*.43f,null,rightId>=0);
            foreach(var key in keys) Draw(Point(key.x,key.y),.49f*unit,key.label,pad[key.button].isPressed);
        }
        GUI.color=color;
    }
}
