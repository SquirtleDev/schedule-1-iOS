// Standalone managed checks. Compile alongside the LAN scripts with the
// staged FishNet, UnityEngine and game references. Never ship this harness.
using System;
static class LanCheck
{
    static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidOperationException(reason);
    }
    static void Main()
    {
        Check(!LanBridge.UseTugboat(false) && LanBridge.UseTugboat(true),"offline selection");
        Check(LanBridge.PlayerId()=="0" && LanBridge.CanSave(),"offline identity");
        Check(LanBridge.Endpoint()=="localhost" && LanBridge.Result(1)==1,"local testing");
        foreach(var ip in new[]{"10.0.0.3","172.16.0.1","172.31.255.1","192.168.1.2","169.254.1.1"})
            Check(LanSession.ValidAddress(ip),ip);
        foreach(var ip in new[]{"172.32.0.2","10.1","0.0.0.0","127.0.0.1","::1","8.8.8.8","76561190000000000","192.168.0.123:38465"})
            Check(!LanSession.ValidAddress(ip),ip);
        LanBridge.Guest=true;
        LanBridge.Address="172.24.0.2";
        Check(!LanBridge.CanSave() && LanBridge.AllowTarget(LanBridge.Address) && !LanBridge.AllowTarget("localhost"),"guest isolation");
        Check(LanBridge.LocalRoute(LanBridge.Address,"localhost") && LanBridge.Endpoint()==LanBridge.Address,"guest route");
        for(int i=0;i<3;i++)
        {
            LanBridge.Admission=()=>i;
            Check(LanBridge.Result(1)==i,"admission gate");
        }
        var proof=LanAuthenticator.Proof("1234567890","nonce","123");
        Check(proof.Length==44 && proof!=LanAuthenticator.Proof("1234567891","nonce","123") &&
            proof!=LanAuthenticator.Proof("1234567890","nonce2","123") &&
            proof!=LanAuthenticator.Proof("1234567890","nonce","124"),"proof binding");
        LanBridge.Guest=false;
        LanBridge.Host=true;
        LanBridge.Id="123";
        LanBridge.OwnerId=p=>p.ToString();
        Check(LanBridge.BoundCode("456","123")=="456" && !LanBridge.BoundHost("456",true) &&
            LanBridge.BoundHost("123",false),"server authority");
        bool prepared=false;
        LanBridge.PrepareHost=()=>prepared=true;
        Check(LanBridge.UseTugboat(false) && prepared && LanBridge.CanSave(),"host selection");
        Console.WriteLine("LAN managed checks passed");
    }
}
