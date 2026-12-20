using System.IO;
using ScheduleOne.Persistence;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using ScheduleOne.UI;

// AssetRipper's Sprite rectangles are in source pixels. The standalone images
// below always use normalized UVs, even when iOS imports a smaller texture.
public sealed class DeviceMenu : MonoBehaviour
{
    LoadingScreen loading;
    float next;
    Transform home, intro;
    CanvasGroup group;
    readonly Texture2D[] sources=new Texture2D[2];
    readonly Sprite[] display=new Sprite[2];
    Button newGame;
    CanvasGroup fade;
    bool presented,shownOnce;
    int clearFrames;
    public static bool WaitingForMenu => SceneManager.GetActiveScene().name=="Menu" &&
        (!current || !current.home || !current.shownOnce);
    public static bool Home => current && current.presented && current.HomeActive && !WorldLoading.Active && !WorldTouchPad.Editing;
    bool HomeActive => SceneManager.GetActiveScene().name=="Menu" && home &&
        home.gameObject.activeInHierarchy && (!loading || !loading.IsOpen);
    static DeviceMenu current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if(current) return;
        var host=new GameObject("Device menu layout");
        DontDestroyOnLoad(host);
        current=host.AddComponent<DeviceMenu>();
        host.AddComponent<LanSession>();
        host.AddComponent<LanMenu>();
        host.AddComponent<DeviceSettings>();
        host.AddComponent<WorldLoading>();
        host.AddComponent<DeviceDashboard>();
        host.AddComponent<DeviceFeedback>();
    }
    public static RawImage Graphic(Transform parent,string name,Vector2 min,Vector2 max)
    {
        var image=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(parent,false);
        image.texture=Resources.Load<Texture2D>("DeviceUI/"+name);
        image.raycastTarget=false;
        var rect=image.rectTransform;
        rect.anchorMin=min;rect.anchorMax=max;
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        return image;
    }
    // The regular menu only reads Players/Player_0. Until the town save
    // exists, look in the tutorial checkpoint without writing to either slot.
    static bool Preview(ScheduleOne.UI.MainMenu.MainMenuRig rig,string root)
    {
        var folder=Path.Combine(root,"Players","Player_0");
        var file=Path.Combine(folder,"Appearance.json");
        var clothing=Path.Combine(folder,"Clothing.json");
        if(!File.Exists(file) || !File.Exists(clothing)) return false;
        try
        {
            var player=JsonUtility.FromJson<ScheduleOne.Avatar.Player.PlayerAppearance>(File.ReadAllText(file));
            if(player==null || !player.IsValid() ||
                !ScheduleOne.Persistence.Datas.ItemSet.TryDeserialize(File.ReadAllText(clothing),out var set)) return false;
            var outfit=new System.Collections.Generic.List<ScheduleOne.Core.Avatar.SerializedAvatarObject>();
            foreach(var item in set.Items)
                if(item is ScheduleOne.Clothing.ClothingInstance worn) outfit.Add(worn.GetSerializedAvatarObject());
            if(outfit.Count==0) return false;
            rig.Avatar.Appearance.ApplyNakedAppearance(player.GenerateNakedAppearance());
            rig.Avatar.gameObject.SetActive(true);
            rig.Avatar.Appearance.ApplyOutfit(outfit);
            Debug.Log("Menu preview loaded from "+Path.GetFileName(root));
            return true;
        }
        catch(System.Exception error) when(error is IOException || error is System.ArgumentException || error is System.UnauthorizedAccessException)
        {
            Debug.LogWarning("Menu preview unavailable "+error.Message);
            return false;
        }
    }
    ScheduleOne.UI.MainMenu.MainMenuRig rig;
    bool previewReady;
    float retryAfter;
    readonly System.Collections.Generic.List<SkinnedMeshRenderer> previewMeshes=new System.Collections.Generic.List<SkinnedMeshRenderer>();
    MaterialPropertyBlock previewProperties;
    void Awake()
    {
        previewProperties=new MaterialPropertyBlock();
    }
    void PresentMenu()
    {
        bool clear=HomeActive && !WorldTouchPad.Editing && !WorldLoading.Active &&
            (!group || group.alpha>=.99f) && (!fade || !fade.isActiveAndEnabled || fade.alpha<=.01f);
        // The Home UI and its fade drive presentation on every render pipeline.
        // A per-mesh camera callback can be absent on Metal or offscreen passes.
        if(!shownOnce && newGame)
            clear &= newGame.isActiveAndEnabled && newGame.IsInteractable();
        clearFrames=clear ? Mathf.Min(3,clearFrames+1) : 0;
        presented=clearFrames>=3;
        shownOnce |= presented;
    }
    void RefreshPreview()
    {
        if(!HomeActive || Time.unscaledTime<retryAfter) return;
        if(!rig) rig=FindObjectOfType<ScheduleOne.UI.MainMenu.MainMenuRig>(true);
        if(!rig || !rig.Avatar || !rig.Avatar.Appearance) return;
        var avatar=rig.Avatar;
        if(!previewReady)
        {
            // The menu can activate its root before loading the clothing registry.
            var slot=LoadManager.LastPlayedGame;
            bool saved=slot!=null && !string.IsNullOrEmpty(slot.SavePath);
            previewReady=(saved && (Preview(rig,slot.SavePath) ||
                Preview(rig,Path.Combine(slot.SavePath,"TutorialProgress")))) ||
                avatar.gameObject.activeSelf ||
                Preview(rig,Path.Combine(Application.streamingAssetsPath,"DefaultTutorialSave"));
            if(!previewReady) {retryAfter=Time.unscaledTime+1;return;}
            previewMeshes.Clear();
            avatar.GetComponentsInChildren(true,previewMeshes);
            foreach(var animator in avatar.GetComponentsInChildren<Animator>(true))
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        }
        // Avatar.SetVisible controls BodyContainer independently of the root.
        if(!avatar.gameObject.activeSelf) avatar.gameObject.SetActive(true);
        avatar.SetVisible(true);
        foreach(var mesh in previewMeshes)
        {
            if(!mesh || !mesh.gameObject.activeInHierarchy) continue;
            mesh.updateWhenOffscreen=true;
            mesh.forceRenderingOff=false;
            mesh.allowOcclusionWhenDynamic=false;
            if(mesh.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                mesh.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            // Keep the fill local to this rig even if another camera resets shader globals.
            mesh.GetPropertyBlock(previewProperties);
            previewProperties.SetFloat("_DeviceMenuFill",.92f);
            mesh.SetPropertyBlock(previewProperties);
        }
    }
    void Install()
    {
        rig=FindObjectOfType<ScheduleOne.UI.MainMenu.MainMenuRig>(true);
        RenderSettings.fog=false;
        Shader.SetGlobalFloat("_DeviceMenuFill",.86f);
        previewReady=false;retryAfter=0;
        shownOnce=presented=false;
        clearFrames=0;
        var start=home.Find("Bank/Panel/NewGame");
        newGame=start ? start.GetComponent<Button>() : null;
        var cover=GameObject.Find("FullScreenFade");
        fade=cover ? cover.GetComponent<CanvasGroup>() : null;
        var bank=home.Find("Bank");
        var version=bank.Find("Version");
        if(version && version.TryGetComponent<TMPro.TMP_Text>(out var label))
            label.text="v"+Application.version;
        if(version && version.TryGetComponent<Text>(out var legacy))
            legacy.text="v"+Application.version;
        var background=home.parent.Find("Background");
        if(background)
        {
            var watermark=background.GetComponent<Image>();
            if(watermark && watermark.sprite && watermark.sprite.texture)
            {
                var t=watermark.sprite.texture;
                watermark.sprite=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                watermark.preserveAspect=true;
                watermark.raycastTarget=false;
            }
        }
        group=home.GetComponent<CanvasGroup>();
        var title=bank.Find("Title").GetComponent<Image>();
        if(title)
        {
            title.color=Color.clear;
            title.raycastTarget=false;
            Graphic(title.transform,"MenuTitle",Vector2.zero,Vector2.one);
        }
        var links=home.Find("Socials");
        if(links)
        {
            // The desktop input condition hides this row on gamepad activation.
            foreach(var component in links.GetComponents<MonoBehaviour>())
                if(component && component.GetType().Assembly==typeof(ScheduleOne.GameInput).Assembly) component.enabled=false;
            links.gameObject.SetActive(true);
            var row=(RectTransform)links;
            row.sizeDelta=new Vector2(260,62);
            row.pivot=new Vector2(1,0);
            row.anchoredPosition=new Vector2(-32,25);
            var layout=links.GetComponent<GridLayoutGroup>();
            if(layout)
            {
                layout.cellSize=new Vector2(56,56);
                layout.spacing=new Vector2(9,0);
                layout.constraint=GridLayoutGroup.Constraint.FixedRowCount;
                layout.constraintCount=1;
            }
            Link(links,"Discord","https://discord.gg/J9GxnjEQN");
            Link(links,"Twitter","https://x.com/squirtledevs?s=11");
            Link(links,"Reddit","https://www.reddit.com/u/draykkpirates/s/GD2WtKJ5g2");
            Link(links,"Trello","https://cash.app/$Squirtletugs");
        }
        foreach(var light in FindObjectsOfType<Light>())
            if(light.gameObject.scene==home.gameObject.scene) light.intensity*=light.color.g<.6f ? .42f : .91f;
    }
    static void Link(Transform parent,string name,string url)
    {
        var node=parent.Find(name);
        if(!node) return;
        node.gameObject.SetActive(true);
        foreach(var handler in node.GetComponents<MonoBehaviour>())
            if(handler && handler.GetType().Assembly==typeof(ScheduleOne.GameInput).Assembly) handler.enabled=false;
        var button=node.GetComponent<Button>() ?? node.gameObject.AddComponent<Button>();
        button.onClick=new Button.ButtonClickedEvent();
        button.onClick.AddListener(()=>{GUIUtility.systemCopyBuffer=url;Application.OpenURL(url);});
        button.interactable=true;
        var image=node.GetComponent<Image>();
        if(image) image.raycastTarget=true;
        if(name=="Trello") return;
        var icon=node.Find("Image").GetComponent<Image>();
        icon.color=Color.clear;
        var raw=Graphic(node,name.ToLowerInvariant(),new Vector2(.19f,.22f),new Vector2(.81f,.78f));
        raw.raycastTarget=true;
        icon.preserveAspect=true;
        icon.type=Image.Type.Simple;
        icon.raycastTarget=true;
    }
    void LateUpdate()
    {
        if(Time.unscaledTime>=next)
        {
            next=Time.unscaledTime+.4f;
            if(!loading) loading=FindObjectOfType<LoadingScreen>(true);
            if(!home && SceneManager.GetActiveScene().name=="Menu")
            {
                var panel=GameObject.Find("MainMenu/Home");
                if(panel) {home=panel.transform;Install();}
            }
            RefreshPreview();
            if(!intro && SceneManager.GetActiveScene().name=="Main")
            {
                var root=FindObjectOfType<ScheduleOne.Cutscenes.IntroManager>(true);
                if(root) intro=root.transform.Find("Container/Canvas/Logo/Image");
            }
        }
        if(home && HomeActive)
        {
            PresentMenu();
            if(group) group.blocksRaycasts=!LanMenu.Modal && !DeviceSettings.Open && !WorldTouchPad.Editing;
        }
        else {clearFrames=0;presented=false;}
        if(intro && intro.gameObject.activeInHierarchy)
        {
            var image=intro.GetComponent<Image>();
            var rect=image.rectTransform;
            var canvas=image.canvas;
            if(canvas)
            {
                var root=(RectTransform)canvas.rootCanvas.transform;
                rect.pivot=new Vector2(.5f,.5f);
                rect.position=root.TransformPoint(root.rect.center);
                image.preserveAspect=true;
                image.type=Image.Type.Simple;
            }
        }
        if(!loading || !loading.IsOpen) return;
        Fit(loading.BackgroundImage1,0);
        Fit(loading.BackgroundImage2,1);
    }
    void Fit(Image image,int index)
    {
        if(!image || !image.sprite || !image.sprite.texture) return;
        var texture=image.sprite.texture;
        if(sources[index]!=texture)
        {
            if(display[index]) Destroy(display[index]);
            sources[index]=texture;
            display[index]=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        }
        if(image.sprite!=display[index]) image.sprite=display[index];
        image.type=Image.Type.Simple;
        image.preserveAspect=false;
        image.raycastTarget=false;
        var rect=image.rectTransform;
        var parent=rect.parent as RectTransform;
        if(!parent || parent.rect.height<=0) return;
        var size=new Vector2(texture.width,texture.height);
        var target=size*Mathf.Max(parent.rect.width/size.x,parent.rect.height/size.y);
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
        rect.anchoredPosition=Vector2.zero;
        rect.sizeDelta=target;
    }
}
