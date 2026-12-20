using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class PatchLoad
{
    // Retain the game's shared wet-mask cleanup. Complete the teardown
    // of the five buffers and two textures allocated by this controller.
    static void Weather(ModuleDefinition m)
    {
        var type=m.GetType("ScheduleOne.Weather.MaskController");
        var close=type.Methods.Single(x=>x.Name=="OnDestroy");
        var code=close.Body.Instructions;
        var release=(MethodReference)code.First(i=>i.Operand is MethodReference r && r.FullName.Contains("ComputeBuffer::Release")).Operand;
        var destroy=m.GetMemberReferences().OfType<MethodReference>().First(r=>r.FullName=="System.Void UnityEngine.Object::Destroy(UnityEngine.Object)");
        var il=close.Body.GetILProcessor();
        // Both existing unconditional calls can encounter an incomplete init.
        foreach(var call in code.Where(i=>i.Operand==release).ToArray())
        {
            var load=call.Previous;
            il.InsertBefore(load,Instruction.Create(OpCodes.Dup));
            il.InsertBefore(load,Instruction.Create(OpCodes.Ldfld,(FieldReference)load.Operand));
            il.InsertBefore(load,Instruction.Create(OpCodes.Brtrue,load));
            il.InsertBefore(load,Instruction.Create(OpCodes.Pop));
            il.InsertBefore(load,Instruction.Create(OpCodes.Br,call.Next));
        }
        var end=code.Last();
        if(end.OpCode!=OpCodes.Ret) throw new InvalidOperationException("Mask teardown changed");
        foreach(string name in new[]{"_volumeOriginsBuffer","_volumeSunBuffer","_volumeRainBuffer","_debugTexture","_modificationTextureArray"})
        {
            var field=type.Fields.Single(f=>f.Name==name);
            var skip=Instruction.Create(OpCodes.Nop);
            il.InsertBefore(end,Instruction.Create(OpCodes.Ldarg_0));
            il.InsertBefore(end,Instruction.Create(OpCodes.Ldfld,field));
            il.InsertBefore(end,Instruction.Create(OpCodes.Brfalse,skip));
            il.InsertBefore(end,Instruction.Create(OpCodes.Ldarg_0));
            il.InsertBefore(end,Instruction.Create(OpCodes.Ldfld,field));
            il.InsertBefore(end,field.FieldType.Name=="ComputeBuffer" ?
                Instruction.Create(OpCodes.Callvirt,release) : Instruction.Create(OpCodes.Call,destroy));
            il.InsertBefore(end,Instruction.Create(OpCodes.Ldarg_0));
            il.InsertBefore(end,Instruction.Create(OpCodes.Ldnull));
            il.InsertBefore(end,Instruction.Create(OpCodes.Stfld,field));
            il.InsertBefore(end,skip);
        }
    }
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var dir in args.Skip(3)) resolver.AddSearchDirectory(dir);
        var rp=new ReaderParameters {AssemblyResolver=resolver};
        using(var m=ModuleDefinition.ReadModule(args[0],rp))
        using(var bridge=ModuleDefinition.ReadModule(args[1],rp))
        {
            if(m.AssemblyReferences.Any(x=>x.Name=="LoadBridge")) return;
            var hooks=bridge.GetType("LoadBridge");
            MethodReference Hook(string name)=>m.ImportReference(hooks.Methods.Single(x=>x.Name==name));
            FieldReference Flag(string name)=>m.ImportReference(hooks.Fields.Single(x=>x.Name==name));
            var loader=m.GetType("ScheduleOne.Persistence.LoadManager");
            var start=loader.Methods.Single(x=>x.Name=="StartGame");
            var entry=start.Body.Instructions.First();
            var guard=start.Body.GetILProcessor();
            guard.InsertBefore(entry,Instruction.Create(OpCodes.Ldsfld,Flag("Busy")));
            guard.InsertBefore(entry,Instruction.Create(OpCodes.Brfalse,entry));
            guard.InsertBefore(entry,Instruction.Create(OpCodes.Ret));
            var launch=start.Body.Instructions.Single(i=>i.Operand is MethodReference r && r.Name=="StartCoroutine");
            guard.InsertBefore(launch,Instruction.Create(OpCodes.Call,Hook("Guard")));
            var routine=m.GetTypes().Single(t=>t.FullName.Contains("LoadManager/") && t.Name.Contains("StartGame>g__LoadRoutine")).Methods.Single(x=>x.Name=="MoveNext");
            var ops=routine.Body.Instructions;
            var il=routine.Body.GetILProcessor();
            Instruction Find(string name)=>ops.Single(i=>i.Operand is MethodReference r && r.FullName.Contains(name));
            il.InsertAfter(Find("WaitForSecondsRealtime::.ctor"),Instruction.Create(OpCodes.Call,Hook("Begin")));
            il.InsertAfter(Find("LoadManager::CleanUp"),Instruction.Create(OpCodes.Call,Hook("Cleaned")));
            var player=ops.Single(x=>x.OpCode==OpCodes.Ldstr && (string)x.Operand=="Local player spawned");
            il.InsertAfter(player,Instruction.Create(OpCodes.Call,Hook("Player")));
            var ready=ops.Single(x=>x.Offset==0x744 && x.Operand is MethodReference r && r.DeclaringType.Name=="WaitForSeconds");
            il.InsertAfter(ready,Instruction.Create(OpCodes.Call,Hook("Ready")));
            var limit=ops.Single(i=>i.OpCode==OpCodes.Ldc_I4_S && (sbyte)i.Operand==50 && i.Next.OpCode==OpCodes.Bge_S);
            limit.OpCode=OpCodes.Dup;
            limit.Operand=null;
            il.InsertAfter(limit,Instruction.Create(OpCodes.Call,Hook("Limit")));
            var complete=Find("LoadRequest::Complete()");
            var field=m.GetType("ScheduleOne.Persistence.LoadRequest").Fields.Single(f=>f.Name=="Loader");
            il.InsertBefore(complete,Instruction.Create(OpCodes.Dup));
            il.InsertBefore(complete,Instruction.Create(OpCodes.Ldfld,field));
            il.InsertBefore(complete,Instruction.Create(OpCodes.Call,Hook("Request")));
            var bag=m.GetType("ScheduleOne.Trash.TrashBag_Equippable");
            foreach(string name in new[]{"ShowPrompt","HidePrompt","Unequip"})
            {
                var method=bag.Methods.Single(x=>x.Name==name);
                var first=method.Body.Instructions.First();
                var writer=method.Body.GetILProcessor();
                writer.InsertBefore(first,Instruction.Create(name=="ShowPrompt"?OpCodes.Ldc_I4_1:OpCodes.Ldc_I4_0));
                writer.InsertBefore(first,Instruction.Create(OpCodes.Stsfld,Flag("BagPrompt")));
            }
            foreach(var i in ops.Where(x=>x.OpCode.OperandType==OperandType.ShortInlineBrTarget))
                if(Math.Abs(((Instruction)i.Operand).Offset-i.Offset)>96)
                    i.OpCode=(OpCode)typeof(OpCodes).GetField(i.OpCode.Code.ToString().Replace("_S","")).GetValue(null);
            Weather(m);
            m.Write(args[2]);
        }
    }
}
