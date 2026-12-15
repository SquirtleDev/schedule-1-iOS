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
    [DllImport("__Internal")] static extern void DevicePulse(float amplitude,int triggers,int haptic);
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
    float refresh,stop,impact;
    AudioSource[] sirens;
    void Awake()
    {
        SceneManager.activeSceneChanged+=Changed;
        Changed(default,SceneManager.GetActiveScene());
    }
    void Changed(Scene old,Scene next)
    {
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
    void Pulse(float strength,int triggers)
    {
#if UNITY_IOS && !UNITY_EDITOR
        DevicePulse(strength,DeviceSettings.Triggers?triggers:0,DeviceSettings.Haptics?1:0);
#endif
        if(!DeviceSettings.Haptics) return;
        foreach(var pad in Gamepad.all) if(pad.native) pad.SetMotorSpeeds(strength*.65f,strength);
        stop=Time.unscaledTime+.15f;
    }
    void ResetMotors()
    {
        if(stop<=0) return;
        stop=0;
        foreach(var pad in Gamepad.all) if(pad.native) pad.ResetHaptics();
    }
    void Jump()=>jumped=true;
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
            car=vehicle;stopped=false;
            if(car) car.onCollision+=Collision;
        }
    }
    void Update()
    {
        if(stop>0 && Time.unscaledTime>=stop) ResetMotors();
        var player=Player.Local;
        if(!player) Bind(null,null);
        else if(!movement || (player.CurrentVehicle ? !car || car.gameObject!=player.CurrentVehicle.gameObject : car!=null))
            Bind(player.GetComponentInChildren<PlayerMovement>(),player.CurrentVehicle?player.CurrentVehicle.GetComponent<LandVehicle>():null);
        if(car && car.Rb)
        {
            float speed=car.Rb.velocity.sqrMagnitude;
            if(speed<.04f) stopped=true;
            if(stopped && speed>.09f)
            {
                stopped=false;
                if(Mathf.Abs(car.currentThrottle)>.05f) Pulse(.54f,1);
            }
        }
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
    void OnApplicationPause(bool paused){if(paused)ResetMotors();}
    void OnDestroy(){SceneManager.activeSceneChanged-=Changed;Bind(null,null);ResetMotors();}
}
