using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using FishNet.Authenticating;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using ScheduleOne.Networking;
using UnityEngine;

// Reuse a broadcast with existing weaved readers/writers. No Steam ticket,
// new network prefab, runtime serializer generation or shared host password.
public sealed class LanAuthenticator : Authenticator
{
    public override event Action<NetworkConnection,bool> OnAuthenticationResult;
    readonly Dictionary<NetworkConnection,string> pending=new Dictionary<NetworkConnection,string>();
    readonly Dictionary<NetworkConnection,string> accepted=new Dictionary<NetworkConnection,string>();
    NetworkManager manager;
    string code,localSecret;
    public void Configure(string pin,string secret) {code=pin;localSecret=secret;}
    public override void InitializeOnce(NetworkManager network)
    {
        if(manager) return;
        base.InitializeOnce(network);
        manager=network;
        network.ServerManager.RegisterBroadcast<HostPasswordBroadcast>(Receive,false);
        network.ServerManager.OnRemoteConnectionState+=Changed;
    }
    public override void OnRemoteConnection(NetworkConnection connection)
    {
        if(pending.ContainsKey(connection) || accepted.ContainsKey(connection)) return;
        string nonce=Guid.NewGuid().ToString("N");
        pending.Add(connection,nonce);
        connection.Broadcast(new HostPasswordBroadcast{Password=nonce},false,Channel.Reliable);
    }
    internal static string Proof(string secret,string nonce,string id)
    {
        using(var mac=new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
            return Convert.ToBase64String(mac.ComputeHash(Encoding.ASCII.GetBytes("LAN1/"+nonce+"/"+id)));
    }
    static bool Matches(string a,string b)
    {
        if(a.Length!=b.Length) return false;
        int diff=0;
        for(int i=0;i<a.Length;i++) diff|=a[i]^b[i];
        return diff==0;
    }
    void Receive(NetworkConnection peer,HostPasswordBroadcast msg)
    {
        if(!pending.TryGetValue(peer,out var nonce)) return;
        pending.Remove(peer);
        string data=msg.Password??"";
        var id=data.Length==63 ? data.Substring(0,19) : "";
        bool local=id==LanBridge.Id;
        bool valid=id.Length==19 && id[0]=='1' && id.Trim("0123456789".ToCharArray()).Length==0 &&
            !accepted.ContainsValue(id) && (local || (LanSession.Ready && accepted.ContainsValue(LanBridge.Id))) &&
            Matches(Proof(local?localSecret:code,nonce,id),data.Substring(19));
        if(valid) accepted.Add(peer,id);
        Debug.Log("LAN authentication "+(valid?"accepted":"rejected")+" client="+peer.ClientId);
        OnAuthenticationResult?.Invoke(peer,valid);
    }
    public string Identity(NetworkConnection peer)
    {
        if(peer!=null && accepted.TryGetValue(peer,out string id)) return id;
        throw new InvalidOperationException("LAN player without authenticated owner");
    }
    void Changed(NetworkConnection peer,RemoteConnectionStateArgs args)
    {
        if(args.ConnectionState!=RemoteConnectionState.Stopped) return;
        accepted.Remove(peer);
        pending.Remove(peer);
    }
    public void Release()
    {
        if(!manager) return;
        manager.ServerManager.OnRemoteConnectionState-=Changed;
        manager.ServerManager.UnregisterBroadcast<HostPasswordBroadcast>(Receive);
        if(manager.ServerManager.GetAuthenticator()==this) manager.ServerManager.SetAuthenticator(null);
        manager=null;
        pending.Clear();
        accepted.Clear();
    }
    void OnDestroy()=>Release();
}
