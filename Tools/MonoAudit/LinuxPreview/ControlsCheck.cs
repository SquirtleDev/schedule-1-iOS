using UnityEngine;
using UnityEditor;
using System.Reflection;
using System;
public static class ControlsCheck
{
    static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run()
    {
        WorldLoading.CheckProfile();
        var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameObject/Player.prefab");
        var phone=source.GetComponentInChildren<ScheduleOne.UI.Phone.Phone>(true);
        var root=new GameObject("Test");
        root.SetActive(false);
        var pad=root.AddComponent<WorldTouchPad>();
        var type=pad.GetType();
        var obj=UnityEngine.Object.Instantiate(phone.transform.parent,root.transform);
        phone=obj.GetComponentInChildren<ScheduleOne.UI.Phone.Phone>(true);
        type.GetField("phone",flags).SetValue(pad,phone);
        var app=phone.transform.Find("phone/AppsCanvas/Journal");
        var native=app.localRotation;
        var scale=app.localScale;
        var horizontal=obj.Find("Orientation_Horizontal");
        var rotation=horizontal.localRotation;
        DeviceSettings.VerticalPhone=true;
        type.GetMethod("FitPhone",flags).Invoke(pad,null);
        Check(Quaternion.Angle(horizontal.localRotation,obj.Find("Orientation_Vertical").localRotation)<.1f,"phone target");
        Check(app.localScale.x<.56f && app.localScale.x>.53f,"app fit");
        DeviceSettings.VerticalPhone=false;
        type.GetMethod("FitPhone",flags).Invoke(pad,null);
        Check(Quaternion.Angle(rotation,horizontal.localRotation)<.1f && app.localScale==scale && Quaternion.Angle(native,app.localRotation)<.1f,"restore");
        type.GetField("safe",flags).SetValue(pad,new Rect(0,0,1800,924));
        type.GetField("unit",flags).SetValue(pad,108f);
        type.GetMethod("Defaults",flags).Invoke(pad,null);
        foreach(string mode in new[]{"Walk","Drive","Phone","Work","Panel","Loading","Menu"})
        {
            var field=type.GetField("mode",flags);
            field.SetValue(pad,Enum.Parse(field.FieldType,mode));
            Check((int)type.GetMethod("Begin",flags).Invoke(pad,new object[]{pad.EscapeCenter})==26,"escape "+mode);
        }

        type.GetField("near",flags).SetValue(pad,true);
        foreach(string mode in new[]{"Walk","Drive"})
        {
            var field=type.GetField("mode",flags);
            field.SetValue(pad,Enum.Parse(field.FieldType,mode));
            for(int i=0;i<18;i++)
            {
                bool expected=mode=="Drive" ? (i>=6 && i<=10 || i==16) : (i<=5 || i>=11 && i!=16);
                Check(expected==(bool)type.GetMethod("Visible",flags).Invoke(pad,new object[]{i}),"visibility "+i);
                if(!expected) continue;
                var center=type.GetMethod("Center",flags).Invoke(pad,new object[]{i});
                Check((int)type.GetMethod("Hit",flags).Invoke(pad,new object[]{center})==i,"button "+i);
            }
        }
        Debug.Log("CHECK11 passed phone rotation, restore, escape in 7 modes and all 18 control centers");
        var fieldObject=new GameObject("Submit",typeof(RectTransform));
        var input=fieldObject.AddComponent<TMPro.TMP_InputField>();
        int callbacks=0;
        input.onSubmit.AddListener(_=>callbacks++);
        input.OnSubmit(null);
        var data=new UnityEngine.EventSystems.BaseEventData(null);
        input.OnSubmit(data);
        Check(data.used && callbacks==2,"submit handling");
        UnityEngine.Object.DestroyImmediate(fieldObject);
        Debug.Log("CHECK11 passed null and real submit");
        UnityEngine.Object.DestroyImmediate(root);
    }
}
