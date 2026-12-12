using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;

// Editor-only. Send two contacts through Touchscreen and measure the actual player camera.
public static class TouchProbe
{
    static WorldTouchPad controls;
    static Touchscreen screen;
    static Vector3 initialPosition, initialDirection;
    static int start, lastAge = -1;
    static InputSettings.EditorInputBehaviorInPlayMode oldRouting;
    static InputSettings.BackgroundBehavior oldBackground;
    static bool sawInput, sawJump;
    static float baseHeight, peakHeight;
    static bool phoneOpened;
    static Vector2 ButtonPosition(float height)
    {
        var safe=Screen.safeArea;
        if(safe.width<=0 || safe.height<=0) safe=new Rect(0,0,Screen.width,Screen.height);
        float unit=Mathf.Min(safe.width/15f,safe.height/8.5f);
        return new Vector2(safe.xMax-1.72f*unit,safe.yMin+height*unit);
    }
    public static bool Complete {get;private set;}
    static void Contact(int id, Vector2 position, TouchPhase phase)
    {
        InputSystem.QueueStateEvent(screen,new TouchState {touchId=id,position=position,phase=phase});
    }
    public static void Tick(Camera camera)
    {
        if(Complete || !camera) return;
        if(!controls)
        {
            oldRouting=InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground=InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            controls=WorldTouchPad.Create();
            screen=InputSystem.AddDevice<Touchscreen>();
            start=Time.frameCount;
            Debug.Log("TOUCH input probe started");
        }
        int age=Time.frameCount-start;
        if(age<15 || age==lastAge) return;
        lastAge=age;
        // Preserve the dynamic update edge consumed by GameplayMenu.WasPressedThisFrame.
        if(age<65) InputSystem.Update();
        if(age>=16 && age<=27)
        {
            var gamepad=Gamepad.current;
            if(gamepad!=null && gamepad.leftStick.ReadValue().y>.3f && gamepad.rightStick.ReadValue().x>.1f) sawInput=true;
            if(age<20) Debug.Log($"TOUCH age={age} enabled={screen.enabled} phase={screen.touches[0].phase.ReadValue()} pos={screen.touches[0].position.ReadValue()} pad={gamepad?.leftStick.ReadValue()} scheme={PlayerInput.all.Count}");
        }
        if(age==15)
        {
            initialPosition=camera.transform.position;
            initialDirection=camera.transform.forward;
            Contact(1,controls.MoveCenter,TouchPhase.Began);
            Contact(2,controls.LookCenter,TouchPhase.Began);
        }
        else if(age<27)
        {
            Contact(1,controls.MoveCenter+Vector2.up*controls.Radius*.65f,TouchPhase.Moved);
            Contact(2,controls.LookCenter+Vector2.right*controls.Radius*.37f,TouchPhase.Moved);
        }
        else if(age==27)
        {
            Debug.Log($"TOUCH pad {Gamepad.current?.leftStick.ReadValue()} {Gamepad.current?.rightStick.ReadValue()} focused={Application.isFocused} screen={Screen.width}x{Screen.height}");
            Contact(1,controls.MoveCenter,TouchPhase.Ended);
            Contact(2,controls.LookCenter,TouchPhase.Ended);
        }
        else if(age==36)
        {
            baseHeight=peakHeight=camera.transform.position.y;
            Contact(3,ButtonPosition(.68f),TouchPhase.Began);
        }
        else if(age>36 && age<65)
        {
            if(Gamepad.current!=null && Gamepad.current.buttonSouth.isPressed) sawJump=true;
            if(age==40) Contact(3,ButtonPosition(.68f),TouchPhase.Ended);
            peakHeight=Mathf.Max(peakHeight,camera.transform.position.y);
        }
        else if(age>=65 && age<125)
        {
            // Use the phone button through the same virtual gamepad as the player.
            if(age==65 || age==98) Contact(4,ButtonPosition(2.76f),TouchPhase.Began);
            if(age==69 || age==102) Contact(4,ButtonPosition(2.76f),TouchPhase.Ended);
            if(age>=65 && age<=72 || age>=98 && age<=105)
            {
                var menu=Object.FindObjectOfType<ScheduleOne.UI.GameplayMenu>(true);
                Debug.Log($"STORY toggle {age} north={Gamepad.current?.buttonNorth.isPressed} menu={menu?.IsOpen} screen={menu?.CurrentScreen}");
            }
            if(age==85 && System.Environment.GetEnvironmentVariable("PRIVATE_READ_STORY")=="1")
            {
                var app=Object.FindObjectOfType<ScheduleOne.UI.Phone.Messages.MessagesApp>(true);
                var contact=System.Array.Find(Object.FindObjectsOfType<ScheduleOne.NPCs.NPC>(true),
                    npc=>npc.HasNPCData && npc.ID=="uncle_nelson");
                if(app && contact && ScheduleOne.UI.Phone.Phone.Instance.IsOpen)
                {
                    app.SetOpen(true);
                    contact.MSGConversation.SetOpen(true);
                    Debug.Log("STORY opened first conversation, read="+contact.MSGConversation.Read);
                }
            }
            if(age==96 || age==124)
            {
                var phone=ScheduleOne.UI.Phone.Phone.Instance;
                bool open=phone && phone.IsOpen;
                Debug.Log($"STORY phone frame={age} open={open}");
                if(age==96) phoneOpened=open;
                else if(!phoneOpened || open) Debug.LogWarning("STORY phone toggle failed");
            }
        }
        else if(age>=125)
        {
            var difference=camera.transform.position-initialPosition;
            difference.y=0;
            var angle=Vector3.Angle(initialDirection,camera.transform.forward);
            var pad=Gamepad.current;
            bool released=pad!=null && !pad.buttonSouth.isPressed && pad.leftStick.ReadValue()==Vector2.zero && pad.rightStick.ReadValue()==Vector2.zero;
            Debug.Log($"TOUCH moved={difference.magnitude:F3} rotated={angle:F2} released={released}");
            Debug.Log($"TOUCH jumpButton={sawJump} rise={peakHeight-baseHeight:F3}");
            InputSystem.RemoveDevice(screen);
            InputSystem.settings.editorInputBehaviorInPlayMode=oldRouting;
            InputSystem.settings.backgroundBehavior=oldBackground;
            Complete=true;
            if(!sawInput || !sawJump || !released || (difference.magnitude<.04f || angle<.5f))
                throw new System.InvalidOperationException("Touch probe failed");
        }
    }
}
