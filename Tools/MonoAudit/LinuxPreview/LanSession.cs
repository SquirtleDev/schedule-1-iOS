using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using ScheduleOne.Networking;
using ScheduleOne.Persistence;
using ScheduleOne.PlayerScripts;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class LanSession : MonoBehaviour
{
    public static LanSession Current {get; private set;}
    public static bool Ready {get; private set;}
    public string Code {get;private set;}
    public string Address {get;private set;}
    public string Error;
    string secret;
    int admission;
    float deadline;
    NetworkManager network;
    LanAuthenticator auth;
    LoadManager load;
    bool started,leaving;
    static string Number(int length)
    {
        using(var rng=RandomNumberGenerator.Create())
        {
            var bytes=new byte[length];
            rng.GetBytes(bytes);
            return string.Concat(Array.ConvertAll(bytes,x=>(char)('0'+x%10)));
        }
    }
    static string DeviceId()
    {
        const string key="schedule.lan.identity.v1";
        var id=PlayerPrefs.GetString(key,"");
        if(id.Length!=19 || id[0]!='1' || !long.TryParse(id,out _))
        {
            id="1"+Number(18);
            PlayerPrefs.SetString(key,id);
            PlayerPrefs.Save();
        }
        return id;
    }
    internal static bool ValidAddress(string text)
    {
        if(!IPAddress.TryParse(text,out var ip) || ip.ToString()!=text) return false;
        var b=ip.GetAddressBytes();
        return b.Length==4 && (b[0]==10 || (b[0]==192 && b[1]==168) ||
            (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==169 && b[1]==254));
    }
    static string LocalAddress()
    {
        string fallback=null;
        try {
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if(nic.OperationalStatus!=OperationalStatus.Up) continue;
                foreach(var entry in nic.GetIPProperties().UnicastAddresses)
                {
                    var ip=entry.Address.ToString();
                    if(!ValidAddress(ip)) continue;
                    if(nic.Name=="en0" || nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211) return ip;
                    fallback=ip;
                }
            }
        } catch(Exception e){Debug.LogWarning("LAN address lookup "+e.Message);}
        return fallback??"Check Wi-Fi settings for IP";
    }
    void Awake()
    {
        Current=this;
        SceneManager.activeSceneChanged+=Changed;
        LanBridge.PrepareHost=PrepareHost;
        LanBridge.OwnerId=p=>auth.Identity(((Player)p).Owner);
        LanBridge.Admission=CheckAdmission;
    }
    void OnDestroy()
    {
        SceneManager.activeSceneChanged-=Changed;
        if(Current==this) {ResetSession();Current=null;}
    }
    void Changed(Scene before,Scene after)
    {
        if(after.name=="Menu" && (started || leaving)) ResetSession();
    }
    public void Host()
    {
        if(started || LanBridge.Guest) return;
        LanBridge.Id=DeviceId();
        LanBridge.Host=true;
        Address=LocalAddress();
        Code=Number(10);
        secret=Guid.NewGuid().ToString("N");
        Error=null;
    }
    void PrepareHost()
    {
        if(started) return;
        started=true;
        network=InstanceFinder.NetworkManager;
        load=FindObjectOfType<LoadManager>();
        auth=network.gameObject.AddComponent<LanAuthenticator>();
        auth.Configure(Code,secret);
        network.ServerManager.SetAuthenticator(auth);
        Subscribe();
        Debug.Log("LAN host Tugboat UDP 38465");
    }
    public void Join(string ip,string code)
    {
        if(started || LanBridge.Host || !ValidAddress(ip) || code.Length!=10 || code.Trim("0123456789".ToCharArray()).Length!=0)
        {Error="Enter a local IPv4 address and 10 digits.";return;}
        network=InstanceFinder.NetworkManager;
        load=FindObjectOfType<LoadManager>();
        if(!network || !load || load.IsLoading || load.IsGameLoaded || network.IsServer)
        {Error="Wait for the main menu.";return;}
        LanBridge.Address=Address=ip;
        LanBridge.Id=DeviceId();
        Code=code;
        Error=null;
        LanBridge.Guest=started=true;
        Subscribe();
        Debug.Log("LAN guest Tugboat UDP 38465");
        load.LoadAsClient(ip);
    }
    void Subscribe()
    {
        admission=0;
        deadline=Time.realtimeSinceStartup+(Application.isBatchMode?180:35);
        ushort grace=(ushort)(Application.isBatchMode?1500:180);
        network.ClientManager.SetRemoteServerTimeout(RemoteTimeoutType.Development,grace);
        if(LanBridge.Host) network.ServerManager.SetRemoteClientTimeout(RemoteTimeoutType.Development,grace);
        network.ClientManager.OnClientTimeOut+=TimedOut;
        network.ClientManager.RegisterBroadcast<HostPasswordBroadcast>(Challenge);
        network.ClientManager.OnAuthenticated+=Accepted;
        network.ClientManager.OnClientConnectionState+=State;
    }
    void Challenge(HostPasswordBroadcast challenge)
    {
        if(admission!=0 || !Guid.TryParseExact(challenge.Password,"N",out _)) return;
        var proof=LanAuthenticator.Proof(LanBridge.Host?secret:Code,challenge.Password,LanBridge.Id);
        network.ClientManager.Broadcast(new HostPasswordBroadcast{Password=LanBridge.Id+proof},Channel.Reliable);
    }
    void Accepted()
    {
        admission=1;
        Debug.Log("LAN client authenticated");
    }
    void TimedOut() => Debug.LogWarning("LAN server timed out");
    void State(ClientConnectionStateArgs args)
    {
        Debug.Log("LAN connection "+args.ConnectionState+" transport="+args.TransportIndex);
        if(args.ConnectionState!=LocalConnectionState.Stopped || leaving) return;
        if(!Ready) Debug.LogWarning("LAN disconnect during startup "+Environment.StackTrace);
        admission=2;
    }
    int CheckAdmission()
    {
        if(admission==0 && Time.realtimeSinceStartup>deadline) admission=2;
        return admission;
    }
    void Update()
    {
        if(!started || leaving || !load) return;
        if(!Ready && admission==1 && load.IsGameLoaded && Player.Local && Player.Local.PlayerLoaded)
        {
            network.ClientManager.SetRemoteServerTimeout(RemoteTimeoutType.Development,60);
            Ready=true;
            Debug.Log("LAN gameplay ready "+(LanBridge.Host?"host":"guest"));
        }
        if(CheckAdmission()!=2) return;
        if(LanBridge.Guest && SceneManager.GetActiveScene().name=="Menu" && load.IsLoading) return;
        leaving=true;
        Error="LAN disconnected. Check the host and code.";
        if(network && network.ClientManager.Started) network.ClientManager.StopConnection();
        if(SceneManager.GetActiveScene().name=="Menu") ResetSession();
        else
        {
            LanBridge.Lost=LanBridge.Guest;
            if(LanBridge.Lost && load.IsLoading) load.StopAllCoroutines();
            load.ExitToMenu();
        }
    }
    internal void ResetSession()
    {
        if(network)
        {
            network.ClientManager.OnClientTimeOut-=TimedOut;
            network.ClientManager.SetRemoteServerTimeout(RemoteTimeoutType.Development,60);
            if(LanBridge.Host) network.ServerManager.SetRemoteClientTimeout(RemoteTimeoutType.Development,60);
            network.ClientManager.UnregisterBroadcast<HostPasswordBroadcast>(Challenge);
            network.ClientManager.OnAuthenticated-=Accepted;
            network.ClientManager.OnClientConnectionState-=State;
        }
        if(auth) {auth.Release();Destroy(auth);}
        LanBridge.Host=LanBridge.Guest=LanBridge.Lost=Ready=started=leaving=false;
        LanBridge.Address=LanBridge.Id=Address=Code=secret=null;
        network=null;auth=null;load=null;
    }
}
