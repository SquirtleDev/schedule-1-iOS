using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.Instruction;
using static Mono.Cecil.Cil.OpCodes;

// Applied to the private offline copy after PatchLoad. Fail closed on unexpected IL.
class PatchRecovery
{
    static MethodDefinition Method(TypeDefinition t,string name)=>t.Methods.Single(x=>x.Name==name);
    static bool Calls(Instruction i,string name)=>i.Operand is MethodReference r && r.Name==name;
    static void Before(MethodDefinition m,Instruction at,params Instruction[] code)
    {
        foreach(var i in code) m.Body.GetILProcessor().InsertBefore(at,i);
    }
    static void ResumePlayer(ModuleDefinition m)
    {
        var type=m.GetTypes().Single(t=>t.FullName.Contains("PlayerManager/") && t.Name.Contains("TryGetPlayerData>g__Routine"));
        var run=Method(type,"MoveNext");
        var ready=type.DeclaringType.Methods.Single(x=>x.Name.Contains("TryGetPlayerData>g__Ready"));
        var code=run.Body.Instructions;
        if(!code.Any(i=>i.Operand is MethodReference r && r.DeclaringType.Name=="WaitUntil") ||
           code.Last().Previous.OpCode!=Ldc_I4_0 || code.Last().Previous.Previous.OpCode!=Stfld ||
           code.Any(i=>i.Operand==ready)) throw new Exception("Unexpected player continuation");
        // Only state 1 resumes here. The already-loaded path calls Ready directly.
        Before(run,code.Last().Previous,Create(Ldarg_0),Create(Ldfld,type.Fields.Single(f=>f.Name=="<>4__this")),Create(Callvirt,ready));
    }
    static void Registry(ModuleDefinition m)
    {
        var t=m.GetType("GUIDManager");
        var add=Method(t,"RegisterObject");
        var remove=Method(t,"DeregisterObject");
        var lookup=Method(t,"GetObject").Body.Instructions.Single(i=>Calls(i,"get_Item"));
        var map=t.Fields.Single(f=>f.Name=="guidToObject");
        var guid=(MethodReference)add.Body.Instructions.First(i=>Calls(i,"get_GUID")).Operand;
        // Preserve the game's replacement policy for distinct owners. A late
        // OnDestroy from an old owner must never erase the replacement.
        var duplicate=add.Body.Instructions.Single(i=>i.OpCode==Ldstr && i.Operand.ToString().StartsWith("RegisterObject called"));
        Before(add,duplicate,Create(Ldsfld,map),Create(Ldarg_0),Create(Callvirt,guid),
            Create(Callvirt,(MethodReference)lookup.Operand),Create(Ldarg_0),Create(Bne_Un,duplicate),Create(Ret));
        var entry=remove.Body.Instructions.First();
        var contains=(MethodReference)add.Body.Instructions.First(i=>Calls(i,"Contains")).Operand;
        var end=remove.Body.Instructions.Last();
        Before(remove,entry,Create(Ldsfld,t.Fields.Single(f=>f.Name=="registeredGUIDs")),Create(Ldarg_0),Create(Callvirt,guid),
            Create(Callvirt,contains),Create(Brfalse,end),Create(Ldsfld,map),Create(Ldarg_0),Create(Callvirt,guid),
            Create(Callvirt,(MethodReference)lookup.Operand),Create(Ldarg_0),Create(Bne_Un,end));
    }
    static void Platform(ModuleDefinition m,ModuleDefinition core)
    {
        var hardware=m.GetType("ScheduleOne.Platform.EHardwarePlatform");
        var detect=Method(m.GetType("ScheduleOne.Platform.HardwarePlatformUtility"),"GetCurrentPlatform");
        var ios=core.GetType("UnityEngine.RuntimePlatform").Fields.Single(f=>f.Name=="IPhonePlayer");
        var id=new FieldDefinition("iOS",hardware.Fields.Single(f=>f.Name=="Desktop").Attributes,hardware){Constant=2};
        hardware.Fields.Add(id);
        var platform=m.ImportReference(Method(core.GetType("UnityEngine.Application"),"get_platform"));
        var first=detect.Body.Instructions.First();
        Before(detect,first,Create(Call,platform),Create(Ldc_I4,(int)ios.Constant),Create(Bne_Un,first),Create(Ldc_I4_2),Create(Ret));
        // Only Desktop and SteamDeck defaults are shipped. Use the existing base
        // defaults for iOS, then let DeviceSettings apply saved mobile choices.
        var match=m.GetTypes().Single(t=>t.FullName.Contains("DevUtilities.Settings/") && t.Fields.Any(f=>f.Name=="currentPlatform"));
        var predicate=Method(match,"<Awake>b__0");
        var eq=predicate.Body.Instructions.Single(i=>i.OpCode==Ceq);
        Before(predicate,eq,Create(Dup),Create(Ldc_I4_2),Create(Bne_Un,eq),Create(Pop),Create(Ldc_I4_0));
        var save=Method(m.GetType("ScheduleOne.Persistence.SaveManager"),"CheckSaveFolderInitialized");
        var steam=save.Body.Instructions.Single(i=>Calls(i,"get_Initialized"));
        var offline=(Instruction)steam.Next.Operand;
        if(offline.OpCode!=Ldstr || !offline.Operand.ToString().Contains("Steamworks")) throw new Exception("Save path changed");
        // Awake already selected TempPlayer. Retain the permission probe and backups.
        steam.OpCode=Ldc_I4_0; steam.Operand=null;
        offline.Operand="Offline local save container: ";
        save.Body.Instructions.First(i=>i.Offset>offline.Offset && Calls(i,"LogWarning")).Operand=
            save.Body.Instructions.First(i=>Calls(i,"Log")).Operand;
    }
    static void Panel(ModuleDefinition m)
    {
        var panel=m.GetType("ScheduleOne.UIPanel");
        var pending=new FieldDefinition("awaitingEntry",FieldAttributes.Private|FieldAttributes.NotSerialized,m.TypeSystem.Boolean);
        panel.Fields.Add(pending);
        var select=Method(panel,"Select");
        var code=select.Body.Instructions;
        var empty=code.Single(i=>i.OpCode==Ldstr && i.Operand.ToString().Contains("No valid selectable found"));
        var end=code.SkipWhile(i=>i!=empty).First(i=>i.OpCode==Ldnull);
        var choose=(MethodReference)code.First(i=>Calls(i,"SelectSelectable")).Operand;
        // The panel has focus but dynamic children may not yet be populated.
        while(empty.Next!=end) code.Remove(empty.Next);
        empty.OpCode=Ldarg_0;empty.Operand=null;
        Before(select,end,Create(Ldc_I4_1),Create(Stfld,pending));
        var update=Method(panel,"Update");
        var next=update.Body.Instructions.Single(i=>Calls(i,"EarlyUpdate")).Next;
        var clear=Create(Ldarg_0);
        var item=new VariableDefinition(choose.Parameters[0].ParameterType);
        update.Body.Variables.Add(item);
        var valid=(MethodReference)code.First(i=>Calls(i,"op_Inequality")).Operand;
        Before(update,next,Create(Ldarg_0),Create(Ldfld,pending),Create(Brfalse,next),
            Create(Ldarg_0),Create(Call,Method(panel,"get_IsSelected")),Create(Brfalse,clear),
            Create(Ldarg_0),Create(Call,Method(panel,"get_CurrentSelectedSelectable")),Create(Ldnull),Create(Call,valid),Create(Brtrue,clear),
            Create(Ldarg_0),Create(Call,Method(panel,"GetEntrySelectable")),Create(Stloc,item),
            Create(Ldloc,item),Create(Ldnull),Create(Call,valid),Create(Brfalse,next),
            Create(Ldarg_0),Create(Ldloc,item),Create(Ldc_I4_0),Create(Call,choose),
            clear,Create(Ldc_I4_0),Create(Stfld,pending));
    }
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var dir in args.Skip(2)) resolver.AddSearchDirectory(dir);
        var rp=new ReaderParameters {AssemblyResolver=resolver};
        using(var m=ModuleDefinition.ReadModule(args[0],rp))
        using(var core=ModuleDefinition.ReadModule(args[2]+"/UnityEngine.CoreModule.dll",rp))
        {
            if(m.GetType("ScheduleOne.Platform.EHardwarePlatform").Fields.Any(f=>f.Name=="iOS")) return;
            ResumePlayer(m);
            Registry(m);
            Platform(m,core);
            Panel(m);
            var probes=m.GetType("ScheduleOne.Reflections.ReflectionProbeManager");
            var start=Method(probes,"Start");
            // CopyTexture needs matching cube and staging formats. Both are HDR.
            using(var bridge=ModuleDefinition.ReadModule(args[3]+"/LoadBridge.dll"))
            {
                var format=m.ImportReference(Method(bridge.GetType("LoadBridge"),"ReflectionFormat"));
                var setters=start.Body.Instructions.Where(i=>Calls(i,"set_graphicsFormat")).ToArray();
                if(setters.Length!=2 || (sbyte)setters[1].Previous.Operand!=106) throw new Exception("Probe formats changed");
                foreach(var setter in setters)
                {
                    setter.Previous.OpCode=Call;
                    setter.Previous.Operand=format;
                }
            }
            var destroy=m.GetMemberReferences().OfType<MethodReference>().First(r=>r.FullName=="System.Void UnityEngine.Object::Destroy(UnityEngine.Object)");
            // Unity can supply a destroyed or unassigned texture wrapper on partial startup.
            var heat=Method(m.GetType("ScheduleOne.Heatmap.HeatmapManager"),"OnDestroy");
            var exists=m.GetMemberReferences().OfType<MethodReference>().First(r=>r.DeclaringType.FullName=="UnityEngine.Object" && r.Name=="op_Implicit");
            var heatRelease=heat.Body.Instructions.Single(i=>Calls(i,"Release"));
            Before(heat,heatRelease.Previous.Previous.Previous,Create(Call,exists));
            var dispose=Method(probes,"OnDestroy");
            foreach(var release in dispose.Body.Instructions.Where(i=>Calls(i,"Release")).ToArray())
            {
                var field=release.Previous.Previous.Previous.Previous.Previous.Operand as FieldReference;
                if(field==null) throw new Exception("Unexpected texture release");
                Before(dispose,release.Previous.Previous.Previous,Create(Call,exists));
                Before(dispose,release.Next,Create(Ldarg_0),Create(Ldfld,field),Create(Call,destroy));
            }
            var deactivate=Method(m.GetType("ScheduleOne.Delivery.DeliveryVehicle"),"Deactivate");
            var exit=deactivate.Body.Instructions.Single(i=>Calls(i,"ExitPark"));
            var parked=Method(m.GetType("ScheduleOne.Vehicles.LandVehicle"),"get_isParked");
            Before(deactivate,exit.Previous,Create(Dup),Create(Callvirt,parked),Create(Brtrue,exit.Previous),Create(Pop),Create(Br,exit.Next));

            // Keep the culling flag intact while the player camera is spawning.
            var dust=m.GetType("VLB.VolumetricDustParticles");
            var camera=Method(dust,"get_mainCamera");
            var main=(MethodReference)camera.Body.Instructions.Single(i=>Calls(i,"get_main")).Operand;
            camera.Body=new MethodBody(camera);
            camera.Body.Instructions.Add(Create(Call,main));
            camera.Body.Instructions.Add(Create(Ret));
            var cull=Method(dust,"UpdateCulling");
            var missing=cull.Body.Instructions.Single(i=>i.OpCode==Stfld && ((FieldReference)i.Operand).Name=="cullingEnabled");
            missing.Previous.Previous.OpCode=Ldc_I4_0;
            missing.Previous.OpCode=Stloc_0;
            missing.OpCode=Nop;missing.Operand=null;

            var npc=m.GetType("ScheduleOne.NPCs.Relation.NPCRelationData");
            var init=Method(npc,"Init");
            var owner=new FieldDefinition("initializedFor",FieldAttributes.Private|FieldAttributes.NotSerialized,init.Parameters[0].ParameterType);
            npc.Fields.Add(owner);
            var begin=init.Body.Instructions.First();
            Before(init,begin,Create(Ldarg_0),Create(Ldfld,owner),Create(Ldarg_1),Create(Bne_Un,begin),Create(Ret));
            Before(init,init.Body.Instructions.Last(),Create(Ldarg_0),Create(Ldarg_1),Create(Stfld,owner));
            m.Write(args[1]);
        }
    }
}
