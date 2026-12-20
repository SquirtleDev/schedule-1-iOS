using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.Instruction;
using static Mono.Cecil.Cil.OpCodes;

class PatchLan
{
    static bool Calls(Instruction i,string name)=>i.Operand is MethodReference r && r.Name==name;
    static void Prepend(MethodDefinition m,params Instruction[] code)
    {
        var entry=m.Body.Instructions.First();
        foreach(var i in code) m.Body.GetILProcessor().InsertBefore(entry,i);
    }
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var path in args.Skip(3)) resolver.AddSearchDirectory(path);
        using(var m=ModuleDefinition.ReadModule(args[0],new ReaderParameters{AssemblyResolver=resolver}))
        using(var b=ModuleDefinition.ReadModule(args[1]))
        {
            MethodReference Hook(string name)=>m.ImportReference(b.GetType("LanBridge").Methods.Single(x=>x.Name==name));
            if(m.GetMemberReferences().Any(r=>r.DeclaringType.FullName=="LanBridge")) return;
            MethodDefinition Routine(string name)=>m.GetTypes().Single(t=>t.FullName.StartsWith("ScheduleOne.Persistence.LoadManager/") &&
                t.Name.StartsWith("<<"+name+">g__LoadRoutine")).Methods.Single(x=>x.Name=="MoveNext");
            var host=Routine("StartGame");
            var check=host.Body.Instructions.Single(i=>Calls(i,"get_isEditor") && Calls(i.Next.Next,"get_isDebugBuild"));
            host.Body.GetILProcessor().InsertAfter(check,Create(Call,Hook("UseTugboat")));
            var load=m.GetType("ScheduleOne.Persistence.LoadManager").Methods.Single(x=>x.Name=="LoadAsClient");
            Prepend(load,Create(Ldarg_1),Create(Call,Hook("AllowTarget")),Create(Brtrue,load.Body.Instructions.First()),Create(Ret));
            var join=Routine("LoadAsClient");
            // The original client coroutine omits the scene-complete event
            // that puts the loading screen on the new scene's state stack.
            // Reuse the host's null-safe event call before client onPreLoad.
            var activated=join.Body.Instructions.Single(i=>i.OpCode==Ldstr && (string)i.Operand=="Scene loaded: ");
            var callback=host.Body.Instructions.First(i=>i.Operand is FieldReference f && f.Name=="onSceneChangeDone");
            var manager=join.DeclaringType.DeclaringType.Fields.Single(f=>f.FieldType==load.DeclaringType);
            if(!Calls(callback.Next.Next.Next.Next.Next,"Invoke") || join.Body.Instructions.Any(i=>i.Operand is FieldReference f && f.Name=="onSceneChangeDone"))
                throw new Exception("Client scene event changed");
            var add=join.Body.GetILProcessor();
            foreach(var instruction in new[]{Create(Ldloc_1),Create(Ldfld,manager),Create(Ldfld,(FieldReference)callback.Operand),
                Create(Brfalse,activated),Create(Ldloc_1),Create(Ldfld,manager),Create(Ldfld,(FieldReference)callback.Operand),
                Create(Callvirt,(MethodReference)callback.Next.Next.Next.Next.Next.Operand)})
                add.InsertBefore(activated,instruction);
            var local=join.Body.Instructions.Where(i=>i.OpCode==Ldstr && (string)i.Operand=="localhost").ToArray();
            if(local.Length!=3 || !Calls(local[2].Next,"SetClientAddress")) throw new Exception("Client endpoint changed");
            foreach(var i in local.Take(2))
            {
                if(!Calls(i.Next,"op_Equality")) throw new Exception("Client routing changed");
                i.Next.Operand=Hook("LocalRoute");
            }
            local[2].OpCode=Call;
            local[2].Operand=Hook("Endpoint");
            // Poll the real FishNet authentication result, including failure, in
            // both the WaitUntil predicate and the subsequent success check.
            var poll=(MethodDefinition)join.Body.Instructions.Single(i=>i.OpCode==Ldftn &&
                ((MethodReference)i.Operand).Name.EndsWith("<LoadAsClient>b__3")).Operand;
            foreach(var method in new[]{poll,join})
            {
                var outcome=method.Body.Instructions.Single(i=>i.OpCode==Ldfld && ((FieldReference)i.Operand).Name=="authOutcome");
                method.Body.GetILProcessor().InsertAfter(outcome,Create(Call,Hook("Result")));
            }
            var p=m.GetType("ScheduleOne.PlayerScripts.Player");
            var id=p.Methods.Single(x=>x.Name=="OnStartClient").Body.Instructions.Single(i=>i.OpCode==Ldstr && (string)i.Operand=="0");
            id.OpCode=Call;
            id.Operand=Hook("PlayerId");
            MethodDefinition Rpc(string name)=>p.Methods.Single(x=>x.Name.StartsWith("RpcLogic___"+name+"_"));
            var set=Rpc("SetPlayerNameAndId_Server");
            var request=Rpc("RequestPlayerData_Server");
            Prepend(set,Create(Ldarg_0),Create(Ldarg_2),Create(Call,Hook("BoundCode")),Create(Starg,set.Parameters[1]));
            Prepend(request,Create(Ldarg_0),Create(Ldarg_1),Create(Call,Hook("BoundCode")),Create(Starg,request.Parameters[0]),
                Create(Ldarg_0),Create(Ldarg_2),Create(Call,Hook("BoundHost")),Create(Starg,request.Parameters[1]));
            var save=m.GetType("ScheduleOne.Persistence.SaveManager").Methods.Single(x=>x.Name=="Save" && x.Parameters.Count==1);
            Prepend(save,Create(Call,Hook("CanSave")),Create(Brtrue,save.Body.Instructions.First()),Create(Ret));
            // The disconnect can remove requestsByConnection while a server
            // WaitUntil still references that peer. End only that iterator.
            var closure=m.GetTypes().Single(t=>t.FullName.StartsWith("ScheduleOne.Networking.ReplicationQueue/") &&
                t.Methods.Any(x=>x.Name=="<OnSpawnServer>b__2"));
            var exists=closure.Methods.Single(x=>x.Name=="<OnSpawnServer>b__1");
            var drained=closure.Methods.Single(x=>x.Name=="<OnSpawnServer>b__2");
            var connection=closure.Fields.Single(x=>x.Name=="connection");
            var valid=m.ImportReference(connection.FieldType.Resolve().Methods.Single(x=>x.Name=="get_IsValid"));
            var wait=closure.NestedTypes.Single(t=>t.Name.Contains("WaitForReplicationComplete")).Methods.Single(x=>x.Name=="MoveNext");
            var end=wait.Body.Instructions.Last().Previous;
            var notify=wait.Body.Instructions.Single(i=>Calls(i,"SetReplicationDone")).Previous.Previous.Previous.Previous;
            if(end.OpCode!=Ldc_I4_0 || notify.OpCode!=Ldloc_1) throw new Exception("Unexpected replication state machine");
            var il=wait.Body.GetILProcessor();
            il.InsertBefore(notify,Create(Ldloc_1));
            il.InsertBefore(notify,Create(Call,exists));
            il.InsertBefore(notify,Create(Brfalse,end));
            var missing=Create(Ldc_I4_1);
            Prepend(drained,Create(Ldarg_0),Create(Call,exists),Create(Brtrue,drained.Body.Instructions.First()),missing,Create(Ret));
            Prepend(exists,Create(Ldarg_0),Create(Ldfld,connection),Create(Callvirt,valid),Create(Brtrue,exists.Body.Instructions.First()),Create(Ldc_I4_1),Create(Ret));
            // Invalid peers wake the first predicate. Never notify an invalid peer.
            il.InsertBefore(notify,Create(Ldloc_1));
            il.InsertBefore(notify,Create(Ldfld,connection));
            il.InsertBefore(notify,Create(Callvirt,valid));
            il.InsertBefore(notify,Create(Brfalse,end));
            Prepend(drained,Create(Ldarg_0),Create(Ldfld,connection),Create(Callvirt,valid),Create(Brfalse,missing));
            var exit=load.DeclaringType.Methods.Single(x=>x.Name=="ExitToMenu");
            exit.Body.GetILProcessor().InsertAfter(exit.Body.Instructions.First(i=>Calls(i,"get_IsGameLoaded")),Create(Call,Hook("ExitAllowed")));
            var back=m.GetTypes().Single(t=>t.Name.StartsWith("<<ExitToMenu>g__Load|") && t.FullName.Contains("LoadManager/")).Methods.Single(x=>x.Name=="MoveNext");
            back.Body.GetILProcessor().InsertAfter(back.Body.Instructions.First(i=>Calls(i,"get_IsServer")),Create(Call,Hook("SkipSaveRequest")));
            m.Write(args[2]);
        }
    }
}
