using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// The exported controller retained its override layers but lost their mask assets.
// A single-arm clip otherwise writes its unused bind-pose curves into the other arm.
public static class DeviceMasks
{
    public static void Restore()
    {
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/AnimatorController/AvatarAnimator.controller");
        var layers=controller.layers;
        int verified=0;
        foreach(var layer in layers)
        {
            bool left=layer.name=="LeftArm" || layer.name=="BothArms";
            bool right=layer.name=="RightArm" || layer.name=="BothArms";
            if(!left && !right) continue;
            if(!layer.avatarMask)
            {
                var path="Assets/Device"+layer.name+".mask";
                var mask=AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
                if(!mask)
                {
                    mask=new AvatarMask();
                    for(int i=0;i<(int)AvatarMaskBodyPart.LastBodyPart;i++)
                    {
                        var part=(AvatarMaskBodyPart)i;
                        bool active=left && (part==AvatarMaskBodyPart.LeftArm || part==AvatarMaskBodyPart.LeftFingers || part==AvatarMaskBodyPart.LeftHandIK)
                            || right && (part==AvatarMaskBodyPart.RightArm || part==AvatarMaskBodyPart.RightFingers || part==AvatarMaskBodyPart.RightHandIK);
                        mask.SetHumanoidBodyPartActive(part,active);
                    }
                    AssetDatabase.CreateAsset(mask,path);
                }
                layer.avatarMask=mask;
            }
            if(layer.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm)!=left ||
                layer.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm)!=right)
                throw new System.Exception("Incorrect arm mask "+layer.name);
            verified++;
        }
        if(verified!=3) throw new System.Exception("Missing avatar override layers");
        controller.layers=layers;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("MASK verified three arm layers");
    }
}
