using UnityEngine;

// The two launch actions share the lobby area above the device changelog.
// A numeric pad avoids opening two competing Unity/iOS text input paths.
public sealed class LanMenu : MonoBehaviour
{
    static bool joining;
    bool enteringCode;
    string ip="",pin="";
    GUIStyle text,button;
    static Rect Area
    {
        get
        {
            var a=Screen.safeArea;
            float w=Mathf.Min(a.width*.32f,a.height*.59f);
            return new Rect(a.xMax-w-.019f*a.width,Screen.height-a.yMax+.015f*a.height,w,.155f*a.height);
        }
    }
    public static bool Captures(Vector2 point) => DeviceMenu.Home && (joining || Area.Contains(point));
    public static bool Modal=>joining && DeviceMenu.Home;
    void OnDisable()=>joining=false;
    void Update()
    {
        if(!DeviceMenu.Home || DeviceSettings.Open) joining=false;
    }
    void OnGUI()
    {
        var session=LanSession.Current;
        if(!session || DeviceSettings.Open) return;
        bool paused=DeviceSettings.Paused && LanBridge.Host && LanSession.Ready;
        if(!paused && !DeviceMenu.Home) return;
        if(button==null)
        {
            text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=24};
            button=new GUIStyle(GUI.skin.button){fontSize=25,fontStyle=FontStyle.Bold};
        }
        var matrix=GUI.matrix;
        var depth=GUI.depth;
        try
        {
            GUI.depth=-200;
            var area=Area;
            float scale=area.width/600;
            GUI.matrix=Matrix4x4.TRS(area.position,Quaternion.identity,Vector3.one*scale);
            DeviceDashboard.Box(new Rect(0,0,600,148),.03f,14);
            if(LanBridge.Host)
            {
                GUI.Label(new Rect(0,3,600,39),session.Address+"   ·   "+session.Code,text);
                GUI.Label(new Rect(0,41,600,38),paused?"LAN host   ·   UDP 38465":"Choose a Main save or skip the prologue.",text);
                if(!paused && GUI.Button(new Rect(12,82,576,58),"Cancel hosting",button)) session.ResetSession();
            }
            else
            {
                GUI.Label(new Rect(0,2,600,46),session.Error??"LAN   ·   Same Wi-Fi network",text);
                if(GUI.Button(new Rect(10,52,285,86),"Host LAN",button)) session.Host();
                if(GUI.Button(new Rect(305,52,285,86),"Join LAN",button))
                {joining=true;enteringCode=false;session.Error=null;pin="";}
            }
            if(!joining) return;
            GUI.matrix=Matrix4x4.identity;
            DeviceDashboard.Box(new Rect(0,0,Screen.width,Screen.height),.015f);
            var a=Screen.safeArea;
            scale=Mathf.Min(a.width/840,a.height/670);
            GUI.matrix=Matrix4x4.TRS(new Vector3(a.center.x-400*scale,Screen.height-a.center.y-320*scale),Quaternion.identity,Vector3.one*scale);
            GUI.Label(new Rect(0,0,800,55),session.Error??"Join LAN   ·   Enter the host IP and code",text);
            if(GUI.Button(new Rect(0,64,390,85),(enteringCode?"":"› ")+"IPv4   "+ip,button)) enteringCode=false;
            if(GUI.Button(new Rect(410,64,390,85),(enteringCode?"› ":"")+"Code   "+pin,button)) enteringCode=true;
            for(int i=0;i<12;i++)
            {
                var key="123456789.0⌫"[i];
                if(!GUI.Button(new Rect(i%3*270,165+i/3*92,260,84),key=='⌫'?"Delete":key.ToString(),button)) continue;
                session.Error=null;
                var value=enteringCode?pin:ip;
                if(key=='⌫') value=value.Length>0?value.Substring(0,value.Length-1):"";
                else if(value.Length<(enteringCode?10:15) && (!enteringCode || key!='.')) value+=key;
                if(enteringCode) pin=value;else ip=value;
            }
            if(GUI.Button(new Rect(0,545,390,85),"Back",button)) {joining=false;session.Error=null;}
            if(GUI.Button(new Rect(410,545,390,85),"Join",button))
            {
                session.Join(ip,pin);
                if(LanBridge.Guest) {joining=false;pin="";}
            }
        }
        finally {GUI.matrix=matrix;GUI.depth=depth;}
    }
}
