using UnityEngine;
using UnityEngine.UI;
using ScheduleOne.UI;

// The initial menu can be inactive until its intro animation finishes.
public sealed class DeviceMenu : MonoBehaviour
{
    LoadingScreen loading;
    float next;
    bool installed;
    bool wasOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if(FindObjectOfType<DeviceMenu>()) return;
        var host=new GameObject("Device menu layout");
        DontDestroyOnLoad(host);
        host.AddComponent<DeviceMenu>();
    }

    void LateUpdate()
    {
        if(Time.unscaledTime>=next)
        {
            next=Time.unscaledTime+.5f;
            if(!loading) loading=FindObjectOfType<LoadingScreen>(true);
            if(!installed)
            {
                var panel=GameObject.Find("MainMenu/Home");
                if(panel)
                {
                    Logo(panel.transform,"S1 Logo Whiteout",.57f,.87f);
                    Logo(panel.transform,"Extended logo with shadow",.42f,.57f);
                    installed=true;
                }
            }
        }
        if(!loading) return;
        if(loading.IsOpen)
        {
            installed=false;
            Fit(loading.BackgroundImage1);
            Fit(loading.BackgroundImage2);
            if(!wasOpen && loading.LoadStatusLabel) loading.LoadStatusLabel.raycastTarget=false;
        }
        wasOpen=loading.IsOpen;
    }

    static void Fit(Image image)
    {
        if(!image || !image.sprite) return;
        var rect=image.rectTransform;
        var parent=rect.parent as RectTransform;
        if(!parent || parent.rect.height<=0) return;
        var size=image.sprite.rect.size;
        if(size.x<=0 || size.y<=0) return;
        // Fill wide phones without stretching the image or fighting the game's animated zoom.
        var target=size*Mathf.Max(parent.rect.width/size.x,parent.rect.height/size.y);
        if((rect.rect.size-target).sqrMagnitude<.25f) return;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,target.x);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,target.y);
        image.raycastTarget=false;
    }

    static void Logo(Transform home,string name,float low,float high)
    {
        if(home.Find(name)) return;
        var sprite=Resources.Load<Sprite>("DeviceUI/"+name);
        if(!sprite) { Debug.LogError("Missing menu sprite "+name); return; }
        var image=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(home,false);
        image.sprite=sprite;
        image.preserveAspect=true;
        image.raycastTarget=false;
        var rect=image.rectTransform;
        rect.anchorMin=new Vector2(.025f,low);
        rect.anchorMax=new Vector2(.31f,high);
        rect.offsetMin=rect.offsetMax=Vector2.zero;
    }
}
