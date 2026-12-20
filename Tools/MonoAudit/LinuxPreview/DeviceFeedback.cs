using UnityEngine;
using UnityEngine.InputSystem;
using ScheduleOne.PlayerScripts;
using ScheduleOne.Vehicles;
using ScheduleOne.Police;
using System.Runtime.InteropServices;
using UnityEngine.SceneManagement;

public sealed class DeviceFeedback : MonoBehaviour
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int DeviceThermal();
    [DllImport("__Internal")] static extern int DevicePixels(int horizontal);
    [DllImport("__Internal")] static extern long DeviceSpace();
    [DllImport("__Internal")] static extern float DeviceBattery(int pad);
    [DllImport("__Internal")] static extern int DevicePulse(float amplitude,int triggers,int haptic);
    public static int Pixels(bool horizontal)=>DevicePixels(horizontal?1:0);
    public static int Thermal=>Mathf.Clamp(DeviceThermal(),0,3);
    public static long Free=>DeviceSpace();
    public static float Battery(bool pad)=>DeviceBattery(pad?1:0);
#else
    public static int Thermal=>0;
    public static long Free=>-1;
    public static float Battery(bool pad)=>pad?-1:SystemInfo.batteryLevel;
#endif
    static readonly string[] heat={"Cool","Warm","Hot","Critical"};
    public static string Heat=>heat[Thermal];
    public static bool PoliceAlert=>close || finale;
    static bool close,finale;
    PlayerMovement movement;
    LandVehicle car;
    bool stopped,jumped;
    float refresh,stop,impact,nextBeat,accentUntil,brakeUntil;
    bool running;
    float lastSpeed;
    bool Muted=>!Application.isFocused || Time.timeScale<=0 || DeviceSettings.Open || DeviceSettings.Paused;
    AudioSource[] sirens;
    void Awake()
    {
        SceneManager.activeSceneChanged+=Changed;
        Changed(default,SceneManager.GetActiveScene());
    }
    void Changed(Scene old,Scene next)
    {
        Bind(null,null);ResetMotors();
        close=finale=false;refresh=0;
        sirens=null;
        if(next.name=="Tutorial")
        {
            var list=new System.Collections.Generic.List<AudioSource>();
            foreach(var sound in FindObjectsOfType<AudioSource>(true))
                if(sound.name.ToLowerInvariant().Contains("police siren")) list.Add(sound);
            sirens=list.ToArray();
        }
    }
    void Pulse(float strength,int triggers,float duration=.15f)
    {
        if(Muted || (!DeviceSettings.Haptics && (!DeviceSettings.Triggers || triggers==0))) return;
        if(duration>=.1f) accentUntil=Time.unscaledTime+duration;
        float gain=DeviceSettings.Strength*.01f;
        strength=gain<=.7f ? strength*gain/.7f : Mathf.Lerp(strength,1,(gain-.7f)/.3f);
        bool vibrate=DeviceSettings.Haptics && gain>0;
        bool nativePulse=false;
#if UNITY_IOS && !UNITY_EDITOR
        nativePulse=DevicePulse(strength,DeviceSettings.Triggers?triggers:0,vibrate?1:0)!=0;
#endif
        if(!vibrate || nativePulse) return;
        foreach(var pad in Gamepad.all) if(pad.native) pad.SetMotorSpeeds(gain>=1?1:strength*.65f,strength);
        stop=Time.unscaledTime+duration;
    }
    void Motion(float now)
    {
        if(Muted) {ResetMotors();running=false;return;}
        if(car && car.Rb && car.LocalPlayerIsDriver)
        {
            float speed=car.Rb.velocity.magnitude;
            float throttle=Mathf.Clamp01(Mathf.Abs(car.currentThrottle));
            if(speed<.2f) stopped=true;
            if(stopped && speed>.3f)
            {
                stopped=false;
                if(throttle>.05f) Pulse(.54f,1);
            }
            if(lastSpeed>3 && lastSpeed-speed>5*Time.deltaTime && throttle<.1f && now>=accentUntil && now>=brakeUntil)
            {
                Pulse(.22f,0,.1f);
                brakeUntil=now+.45f;
            }
            lastSpeed=speed;
            if(!DeviceSettings.Haptics || now<nextBeat || now<accentUntil) return;
            // Alternate short pulses. Speed and throttle determine the engine rhythm.
            float load=Mathf.Clamp01(.68f*throttle+.32f*Mathf.Min(speed/24f,1));
            nextBeat=now+Mathf.Lerp(.29f,.095f,load)*Mathf.Lerp(.92f,1.08f,Mathf.PerlinNoise(now*9,0));
            Pulse(Mathf.Lerp(.075f,.29f,load),0,Mathf.Lerp(.025f,.055f,load));
            return;
        }
        if(!movement || car || !movement.Controller || !movement.IsGrounded || !movement.IsSprinting)
        {running=false;return;}
        var velocity=movement.Controller.velocity;
        velocity.y=0;
        float pace=velocity.magnitude;
        if(pace<1f) {running=false;return;}
        if((!running || now>=nextBeat) && now>=accentUntil)
        {
            running=true;
            nextBeat=now+Mathf.Clamp(1.45f/pace,.21f,.36f);
            Pulse(.13f,0,.035f);
        }
    }
    void ResetMotors()
    {
        if(stop<=0) return;
        stop=0;
        foreach(var pad in Gamepad.all) if(pad.native) pad.ResetHaptics();
    }
    void Jump(){jumped=true;Pulse(.18f,0,.055f);}
    void Land(){if(jumped) Pulse(.47f,0);jumped=false;}
    void Collision(Collision hit)
    {
        if(hit==null || Time.unscaledTime<impact || hit.relativeVelocity.sqrMagnitude<.25f) return;
        impact=Time.unscaledTime+.19f;
        Pulse(Mathf.Clamp(hit.relativeVelocity.magnitude*.085f,.3f,1),2);
    }
    void Bind(PlayerMovement next,LandVehicle vehicle)
    {
        if(movement!=next)
        {
            if(movement){movement.onJump-=Jump;movement.onLand-=Land;}
            movement=next;jumped=false;
            if(movement){movement.onJump+=Jump;movement.onLand+=Land;}
        }
        if(car!=vehicle)
        {
            if(car) car.onCollision-=Collision;
            ResetMotors();car=vehicle;stopped=false;running=false;nextBeat=lastSpeed=0;
            if(car)
            {
                car.onCollision+=Collision;
                if(SceneManager.GetActiveScene().name=="Tutorial" && !car.GetComponent<RoadDust>())
                    car.gameObject.AddComponent<RoadDust>();
            }
        }
    }
    void Update()
    {
        if(stop>0 && Time.unscaledTime>=stop) ResetMotors();
        var player=Player.Local;
        if(!player) Bind(null,null);
        else if(!movement || (player.CurrentVehicle ? !car || car.gameObject!=player.CurrentVehicle.gameObject : car!=null))
            Bind(player.GetComponentInChildren<PlayerMovement>(true),player.CurrentVehicle?player.CurrentVehicle.GetComponent<LandVehicle>():null);
        Motion(Time.unscaledTime);
        if(Time.unscaledTime<refresh) return;
        refresh=Time.unscaledTime+.25f;
        if(!finale && sirens!=null) foreach(var siren in sirens)
            if(siren && siren.isPlaying){finale=true;break;}
        var range=close?35:28;
        close=false;
        if(player && PoliceOfficer.Officers!=null) foreach(var officer in PoliceOfficer.Officers)
            if(officer && officer.isActiveAndEnabled && (officer.transform.position-player.transform.position).sqrMagnitude<range*range)
            {close=true;break;}
    }
    void OnApplicationFocus(bool focused){if(!focused)ResetMotors();}
    void OnApplicationPause(bool paused){if(paused)ResetMotors();}
    void OnDestroy(){SceneManager.activeSceneChanged-=Changed;Bind(null,null);ResetMotors();}
}
