using UnityEngine;
using TouchHistory=UnityEngine.InputSystem.EnhancedTouch.Touch;

public sealed partial class WorldTouchPad
{
    const string SetupKey="TouchLayout.setupCompleted";
    static WorldTouchPad editor;
    public static bool Editing=>editor && editor.editing;
    int primary=-1,secondary=-1,slider=-1;
    float pinchStart,pinchScale;
    Vector2 grab;
    static readonly string[] names={"Movement","Phone","Build","Interact","Look","Jump",
        "Steering","Phone","Exit vehicle","Flashlight","Camera","Fire","Aim","Crouch","Descend","Inventory","Inventory","Punch"};
    public void OpenEditor()
    {
        if(editing) return;
        Release();
        editor=this;
        editing=true;
        editingMode=Mode.Walk;
        selected=Stick;
        primary=secondary=slider=-1;
        Input.simulateMouseWithTouches=false;
    }
    void Done()
    {
        Persist();
        PlayerPrefs.SetInt(SetupKey,1);
        PlayerPrefs.Save();
        editing=false;
        editor=null;
        Release();
    }
    Rect BoxAt(float x,float y,float w,float h)=>new Rect(safe.x+x*safe.width,safe.yMax-(y+h)*safe.height,w*safe.width,h*safe.height);
    Rect Stage=>BoxAt(0,.122f,1,.6f);
    Rect Tab(int i)=>i==2?BoxAt(.86f,.01f,.125f,.096f):BoxAt(.67f+.095f*i,.01f,.094f,.096f);
    Rect ResetRect=>BoxAt(.83f,.745f,.16f,.105f);
    Rect Rail(int i)=>BoxAt(.075f+i*.287f,.74f,.171f,.11f);
    Vector2 PreviewExtent(int i)=>Extent(i)*.78f;
    Rect Range(int i)
    {
        var e=PreviewExtent(i);
        var r=Stage;
        return new Rect(r.min+e,Vector2.Max(Vector2.one,r.size-e*2));
    }
    Vector2 Preview(int i)=>Rect.NormalizedToPoint(Range(i),cfg.items[i].pos);
    void Resize(int i,float scale)
    {
        cfg.items[i].scale=Mathf.Clamp(scale,.6f,i==CameraPad?1.4f:1.65f);
        cfg.items[i].pos=Rect.PointToNormalized(safe,Clamp(Center(i),i));
    }
    void EditorInput()
    {
        var contacts=TouchHistory.activeTouches;
        bool first=false,second=false;
        Vector2 a=default,b=default;
        for(int k=0;k<contacts.Count;k++)
        {
            var t=contacts[k];
            if(!t.inProgress) continue;
            var p=t.screenPosition;
            if(t.began && primary<0)
            {
                if(Tab(2).Contains(p)) { Done(); return; }
                if(Tab(0).Contains(p) || Tab(1).Contains(p))
                {
                    editingMode=Tab(0).Contains(p)?Mode.Walk:Mode.Drive;
                    selected=editingMode==Mode.Walk?Stick:Steering;
                    continue;
                }
                if(ResetRect.Contains(p)) { Defaults(); continue; }
                slider=-1;
                for(int i=0;i<2;i++) if(Rail(i).Contains(p)) slider=i;
                if(slider<0)
                {
                    if(!Stage.Contains(p)) continue;
                    float best=1.28f;
                    int hit=-1;
                    for(int i=0;i<art.Length;i++) if(Visible(i))
                    {
                        var e=PreviewExtent(i);
                        var d=p-Preview(i);
                        float dist=Mathf.Max(Mathf.Abs(d.x/e.x),Mathf.Abs(d.y/e.y));
                        if(dist<best) { best=dist; hit=i; }
                    }
                    if(hit<0) continue;
                    selected=hit;
                    grab=Preview(hit)-p;
                }
                primary=t.touchId;
            }
            else if(t.began && secondary<0 && slider<0 && Stage.Contains(p))
            {
                secondary=t.touchId;
                pinchStart=0;
            }
            if(t.touchId==primary) { first=true; a=p; }
            if(t.touchId==secondary) { second=true; b=p; }
        }
        if(!first) { primary=secondary=slider=-1; return; }
        if(slider>=0)
        {
            var r=Rail(slider);
            float v=Mathf.InverseLerp(r.xMin,r.xMax,a.x);
            if(slider==0) Resize(selected,Mathf.Lerp(.6f,selected==CameraPad?1.4f:1.65f,v));
            else cfg.items[selected].alpha=Mathf.Lerp(.15f,1,v);
        }
        else if(second)
        {
            float span=Vector2.Distance(a,b);
            if(pinchStart==0) { pinchStart=Mathf.Max(1,span);pinchScale=cfg.items[selected].scale; }
            Resize(selected,pinchScale*span/pinchStart);
            grab=Preview(selected)-a;
        }
        else
        {
            secondary=-1;
            var pos=Rect.PointToNormalized(Range(selected),a+grab);
            cfg.items[selected].pos=Rect.PointToNormalized(safe,Clamp(Rect.NormalizedToPoint(safe,pos),selected));
        }
    }
    void DrawEditor()
    {
        GUI.depth=-100;
        Fill(new Rect(0,0,Screen.width,Screen.height),Color.black);
        var panel=new Color(.07f,.07f,.07f);
        Fill(BoxAt(0,0,1,.12f),panel);
        Fill(BoxAt(0,.722f,1,.278f),panel);
        Fill(BoxAt(0,.72f,1,.003f),Color.gray);
        bool walk=editingMode==Mode.Walk;
        text.fontSize=Mathf.RoundToInt(unit*.19f);
        Label(BoxAt(.01f,.066f,.16f,.04f),"Drag to move · Pinch to resize");
        text.fontStyle=FontStyle.Bold;
        text.fontSize=Mathf.RoundToInt(unit*.26f);
        Label(BoxAt(.012f,.02f,.08f,.055f),"Controls");
        for(int i=0;i<3;i++)
        {
            var r=Tab(i);
            r.xMin+=.006f*safe.width;r.xMax-=.006f*safe.width;
            r.yMin+=unit*.12f;r.yMax-=unit*.12f;
            Fill(r,i==2?Color.white:(i==0)==walk?Color.gray:Color.black);
            GUI.color=i==2?Color.black:Color.white;
            GUI.Label(GuiRect(r),i==0?"On foot":i==1?"Driving":"Done",text);
        }
        text.fontStyle=FontStyle.Normal;
        text.fontSize=Mathf.RoundToInt(unit*.16f);
        for(int i=0;i<art.Length;i++) if(Visible(i))
        {
            var p=Preview(i); var e=PreviewExtent(i);
            GUI.color=new Color(1,1,1,i==selected?Mathf.Max(.45f,cfg.items[i].alpha):.86f);
            GUI.DrawTexture(GuiRect(new Rect(p-e,e*2)),icons[i]);
            if(i==Stick || i==Steering) Disc(p,e.x*.47f,Color.gray);
            float x=p.x+(p.x<safe.center.x?1:-1)*(e.x+unit*.62f);
            float y=p.y;
            if(i==Bag || i==CarBag || i==Build || i==Punch || i==PhoneKey || i==Jump || i==Descend)
            { x=p.x; y+=i==Descend||i==Jump?e.y+unit*.13f:-e.y-unit*.13f; }
            Label(new Rect(x-unit*.62f,y-unit*.13f,unit*1.24f,unit*.26f),names[i]);
        }
        text.fontSize=Mathf.RoundToInt(unit*.19f);
        for(int i=0;i<2;i++)
        {
            var r=Rail(i);
            Label(BoxAt(.01f+i*.287f,.74f,.06f,.11f),i==0?"Size":"Opacity");
            float v=i==0?Mathf.InverseLerp(.6f,selected==CameraPad?1.4f:1.65f,cfg.items[selected].scale):
                Mathf.InverseLerp(.15f,1,cfg.items[selected].alpha);
            Fill(new Rect(r.x,r.center.y-2,r.width,4),Color.gray);
            Disc(new Vector2(r.x+v*r.width,r.center.y),unit*.115f,Color.white);
        }
        Label(BoxAt(.565f,.74f,.2f,.11f),walk?"Sprint: push stick fully":"Push forward to accelerate");
        Fill(BoxAt(.84f,.766f,.14f,.06f),new Color(.14f,.14f,.14f));
        Label(ResetRect,"Reset");
        Label(BoxAt(.01f,.88f,.14f,.065f),walk?"Step 1 of 2 · On foot":"Step 2 of 2 · Driving");
        Label(BoxAt(.25f,.88f,.5f,.065f),"You can change this anytime in Settings > Edit controls");
        for(int i=0;i<2;i++) Disc(BoxAt(.95f+i*.018f,.9f,.01f,.025f).center,unit*.067f,(i==0)==walk?Color.white:Color.gray);
    }
}
