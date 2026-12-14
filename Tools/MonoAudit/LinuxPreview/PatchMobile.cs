using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Applied to the supplied 0.4.7 assembly after the pointer patch. Fail closed
// when the method signatures or offsets change.
class PatchMobile
{
    static ModuleDefinition m;
    static MethodReference alive;
    static TypeDefinition Type(string n)=>m.GetType("ScheduleOne."+n);
    static MethodDefinition Method(string n,string f)=>Type(n).Methods.Single(x=>x.Name==f);
    static FieldDefinition Field(TypeDefinition t,string name)=>t.Fields.Single(f=>f.Name==name);
    static FieldDefinition Device(string name,TypeReference type)
    {
        var f=new FieldDefinition("Device"+name,FieldAttributes.Static|FieldAttributes.Public,type);
        Type("GameInput").Fields.Add(f);
        return f;
    }
    static Instruction At(MethodDefinition f,int offset)=>f.Body.Instructions.Single(x=>x.Offset==offset);
    static void Before(MethodDefinition f,Instruction target,params Instruction[] code)
    {
        var il=f.Body.GetILProcessor();
        foreach(var i in code) il.InsertBefore(target,i);
    }
    static Instruction Op(OpCode code)=>Instruction.Create(code);
    static Instruction Load(FieldReference field)=>Instruction.Create(OpCodes.Ldfld,field);
    static Instruction Read(FieldReference field)=>Instruction.Create(OpCodes.Ldsfld,field);
    static Instruction Call(MethodReference method)=>Instruction.Create(OpCodes.Call,method);
    static Instruction Jump(OpCode code,Instruction target)=>Instruction.Create(code,target);
    static void Guard(MethodDefinition f,params FieldDefinition[] path)
    {
        var entry=f.Body.Instructions.First();
        var go=Op(OpCodes.Nop);
        Before(f,entry,Op(OpCodes.Ldarg_0));
        foreach(var field in path) Before(f,entry,Load(field));
        Before(f,entry,Call(alive),Jump(OpCodes.Brtrue,go));
        if(f.ReturnType.MetadataType==MetadataType.Boolean) Before(f,entry,Op(OpCodes.Ldc_I4_0));
        else if(f.ReturnType.MetadataType!=MetadataType.Void) throw new Exception(f.FullName);
        Before(f,entry,Op(OpCodes.Ret),go);
    }
    // Unity can destroy the persistent service before the scene objects.
    // Skip only the unregister/stop call if its receiver is gone.
    static void Cleanup(MethodDefinition f,int offset,int resume)
    {
        var receiver=At(f,offset);
        if(!receiver.Previous.Operand.ToString().Contains("::get_Instance()")) throw new Exception(f.FullName);
        Before(f,receiver,Op(OpCodes.Dup),Call(alive),Jump(OpCodes.Brtrue,receiver),
            Op(OpCodes.Pop),Jump(OpCodes.Br,At(f,resume)));
    }
    static void Speed(MethodDefinition f,int lookup,int end)
    {
        var get=At(f,lookup);
        var done=At(f,end);
        if(!get.Operand.ToString().Contains("get_SpeedController")) throw new Exception(f.Name);
        foreach(var i in new[]{get,get.Next})
            Before(f,i,Op(OpCodes.Dup),i==get?Call(alive):Op(OpCodes.Nop),Jump(OpCodes.Brtrue,i),Op(OpCodes.Pop),Jump(OpCodes.Br,done));
    }
    static void Main(string[] args)
    {
        using var resolver=new DefaultAssemblyResolver();
        foreach(var dir in args.Skip(2)) resolver.AddSearchDirectory(dir);
        using var module=ModuleDefinition.ReadModule(args[0],new ReaderParameters{AssemblyResolver=resolver});
        m=module;
        if(Type("GameInput").Fields.Any(x=>x.Name=="DeviceNumber")) throw new Exception("Already patched");
        var obj=m.GetTypeReferences().First(x=>x.FullName=="UnityEngine.Object").Resolve();
        alive=m.ImportReference(obj.Methods.Single(x=>x.Name=="op_Implicit"));

        // No desktop monitor or main-window API on iPhone. The native menu
        // still owns Apply, revert, the settings file and the change event.
        var resolutions=Method("DevUtilities.DisplaySettings","GetResolutions");
        var modes=Device("Modes",resolutions.ReturnType);
        var entry=resolutions.Body.Instructions.First();
        Before(resolutions,entry,Read(modes),Jump(OpCodes.Brfalse,entry),Read(modes),Op(OpCodes.Ret));
        var apply=Method("DevUtilities.Settings","ApplyDisplaySettings");
        var monitor=At(apply,0x72);
        var next=At(apply,0x119);
        var check=Read(modes);
        foreach(var i in apply.Body.Instructions.Where(i=>i.Operand==monitor)) i.Operand=check;
        Before(apply,monitor,check,Jump(OpCodes.Brtrue,next));
        var wait=m.GetTypes().Single(t=>t.FullName.Contains("DevUtilities.Settings/") && t.Name.Contains("<<ApplyDisplaySettings>")).Methods.Single(x=>x.Name=="MoveNext");
        var set=wait.Body.Instructions.Single(i=>i.Operand is MethodReference r && r.Name=="SetResolution");
        var skip=Op(OpCodes.Pop);
        var after=set.Next;
        Before(wait,set,Read(modes),Jump(OpCodes.Brfalse,set),skip,Op(OpCodes.Pop),Op(OpCodes.Pop),Op(OpCodes.Pop),Jump(OpCodes.Br,after));

        var slot=Device("Number",m.TypeSystem.Int32);
        var hot=Method("PlayerScripts.PlayerInventory","UpdateHotbarSelection");
        var firstKey=At(hot,0x3c);
        var selected=At(hot,0xbd);
        Before(hot,firstKey,Read(slot),Jump(OpCodes.Brfalse,firstKey),Read(slot),Op(OpCodes.Ldc_I4_1),Op(OpCodes.Sub),Op(OpCodes.Stloc_0),Op(OpCodes.Ldc_I4_0),Instruction.Create(OpCodes.Stsfld,slot),Jump(OpCodes.Br,selected));
        var view=Device("View",m.TypeSystem.Boolean);
        var camera=Type("PlayerScripts.PlayerCamera").Methods.Single(x=>x.HasBody && x.Body.Instructions.Any(i=>i.Operand is MethodReference r && r.Name=="ViewAvatar"));
        Before(camera,At(camera,0x19a),Read(view),Op(OpCodes.Or));
        var items=Type("UI.Items.ItemUIManager");
        foreach(var n in new[]{"customDragAmount","draggedAmount","draggedSlot","tempIcon"})
        {
            var f=Field(items,n);
            f.Attributes=(f.Attributes & ~FieldAttributes.FieldAccessMask)|FieldAttributes.Public;
        }
        // A virtual stick may be the last active device even while a finger
        // is between slots. Keep following the pointer until the drag ends.
        var late=Method("UI.Items.ItemUIManager","LateUpdate");
        var scheme=At(late,0x22);
        if(!scheme.Operand.ToString().Contains("GetCurrentInputDeviceIsGamepad")) throw new Exception(late.Name);
        Before(late,scheme,Read(Field(Type("GameInput"),"DevicePointerDown")),Jump(OpCodes.Brtrue,At(late,0x81)));
        var can=Method("CustomUI.UISelectable_ItemSlot","CanBeSelectedWhileDraggingItem");
        var ui=Field(can.DeclaringType,"_itemSlotUI");
        var getUI=can.DeclaringType.Methods.Where(x=>x.HasBody).SelectMany(x=>x.Body.Instructions).Select(x=>x.Operand as MethodReference).First(x=>x!=null && x.FullName.Contains("::GetComponent<ScheduleOne.UI.ItemSlotUI>"));
        Guard(can,ui);
        entry=can.Body.Instructions.First();
        Before(can,entry,Op(OpCodes.Ldarg_0),Load(ui),Call(alive),Jump(OpCodes.Brtrue,entry),Op(OpCodes.Ldarg_0),Op(OpCodes.Ldarg_0),Call(getUI),Instruction.Create(OpCodes.Stfld,ui));
        var dropdown=Method("UIDropdownContent","OnStarted");
        Before(dropdown,At(dropdown,0x2b),Op(OpCodes.Ldloc_0),Call(alive),Jump(OpCodes.Brfalse,At(dropdown,0x5b)));
        Before(dropdown,At(dropdown,0x50),Op(OpCodes.Ldloc_1),Op(OpCodes.Ldlen),Jump(OpCodes.Brfalse,At(dropdown,0x5b)));

        // A compressed height map cannot be copied byte-for-byte into the
        // linear R16 render target. Convert it and restore the active target.
        var mask=Method("Weather.MaskController","UpdateMaskMap");
        var copy=At(mask,0xc);
        var graphics=((MethodReference)copy.Operand).DeclaringType.Resolve();
        if(!copy.Operand.ToString().Contains("Graphics::CopyTexture")) throw new Exception(mask.Name);
        var blit=graphics.Methods.Single(x=>x.Name=="Blit" && x.Parameters.Count==2 &&
            x.Parameters[0].ParameterType.FullName=="UnityEngine.Texture" &&
            x.Parameters[1].ParameterType.FullName=="UnityEngine.RenderTexture");
        var rt=blit.Parameters[1].ParameterType.Resolve();
        var save=new VariableDefinition(m.ImportReference(rt));
        mask.Body.Variables.Add(save);
        Before(mask,At(mask,0),Call(m.ImportReference(rt.Methods.Single(x=>x.Name=="get_active"))),
            Instruction.Create(OpCodes.Stloc,save));
        copy.Operand=m.ImportReference(blit);
        Before(mask,At(mask,0x11),Instruction.Create(OpCodes.Ldloc,save),
            Call(m.ImportReference(rt.Methods.Single(x=>x.Name=="set_active"))));

        // A synchronized weather volume can be despawned during a staggered pass.
        var weather=Method("Weather.EnvironmentManager","GetWeatherProfileFromPosition");
        Before(weather,At(weather,0x70),Op(OpCodes.Ldloc_3),Call(alive),Jump(OpCodes.Brfalse,At(weather,0xc1)));
        var update=Type("Weather.EnvironmentManager/<>c__DisplayClass91_0").Methods.Single(x=>x.Name.Contains("UpdateEntity"));
        Guard(update,Field(update.DeclaringType,"<>4__this"));
        Guard(Method("NPCs.Schedules.NPCSignal_UseVendingMachine","CheckItem"));
        // The global coroutine host survives the NPC when returning to Menu.
        var purchase=Method("NPCs.Schedules.NPCSignal_UseVendingMachine/<<Purchase>g__Purchase|16_0>d","MoveNext");
        Guard(purchase,Field(purchase.DeclaringType,"<>4__this"));
        Speed(Method("AvatarFramework.Animation.AvatarAnimation","SetSeat"),0xd1,0xe8);
        foreach(var t in m.GetTypes().Where(t=>t.Name.StartsWith("<<") && (t.Name.Contains("SetSeat>") || t.Name.Contains("FadeTo>") || t.Name.Contains("LerpLocalScale>"))))
        {
            if(!new[]{"AvatarAnimation","CanvasGroupFader","RectTransformLerp"}.Contains(t.DeclaringType.DeclaringType.Name)) continue;
            var move=t.Methods.Single(x=>x.Name=="MoveNext");
            var closure=Field(t,"<>4__this");
            var outer=t.DeclaringType;
            var owner=outer.Fields.FirstOrDefault(x=>x.Name=="<>4__this");
            if(owner==null) {
                var parent=Field(outer,"CS$<>8__locals1");
                Guard(move,closure,parent,Field(parent.FieldType.Resolve(),"<>4__this"));
            } else {
                if(t.Name.Contains("FadeTo>")) Guard(move,closure,owner,Field(owner.FieldType.Resolve(),"_canvasGroup"));
                if(t.Name.Contains("LerpLocalScale>")) Guard(move,closure,owner,Field(owner.FieldType.Resolve(),"_rectTransform"));
                Guard(move,closure,owner);
            }
            if(t.Name.Contains("LerpToStandingPosition")) Speed(move,0x12a,0x139);
        }
        Cleanup(Method("UI.PauseMenu","OnDestroy"),0x3e,0x54);
        var eyes=Method("AvatarFramework.Eye","StopEyeCoroutines");
        Cleanup(eyes,0x0d,0x18);
        Cleanup(eyes,0x2c,0x37);

        // Reacquire on first use, including inactive objects before Awake.
        var audio=Type("Audio.AudioSourceController");
        var src=Field(audio,"_audioSource");
        var get=(MethodReference)At(Method("Audio.AudioSourceController","Awake"),2).Operand;
        foreach(var f in audio.Methods.Where(x=>x.HasBody && x.Body.Instructions.Any(i=>i.Operand as string=="AudioSourceController _audioSource is null")))
        {
            entry=f.Body.Instructions.First();
            Before(f,entry,Op(OpCodes.Ldarg_0),Load(src),Call(alive),Jump(OpCodes.Brtrue,entry),Op(OpCodes.Ldarg_0),Op(OpCodes.Ldarg_0),Call(get),Instruction.Create(OpCodes.Stfld,src));
            Guard(f);
        }
        m.Write(args[1]);
    }
}
