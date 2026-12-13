using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

class PatchTutorialStorage
{
    static void Main(string[] args)
    {
        using var resolver = new DefaultAssemblyResolver();
        foreach(var path in args.Skip(3)) resolver.AddSearchDirectory(path);
        using var module = ModuleDefinition.ReadModule(args[0], new ReaderParameters {AssemblyResolver=resolver});
        using var storage = ModuleDefinition.ReadModule(args[1]);
        var loader = module.GetType("ScheduleOne.Persistence.LoadManager");
        var open = module.ImportReference(storage.GetType("TutorialStorage").Methods.Single(m => m.Name=="Open"));
        var getSlot = loader.Methods.Single(m=>m.Name=="get_LoadedGameFolderPath");
        var getDefaults = loader.Methods.Single(m=>m.Name=="get_DefaultTutorialSaveFolder");
        var routine = loader.NestedTypes.SelectMany(t=>t.NestedTypes)
            .Single(t=>t.Name.StartsWith("<<StartGame>g__LoadRoutine")).Methods.Single(m=>m.Name=="MoveNext");
        var il = routine.Body.GetILProcessor();
        var call = routine.Body.Instructions.Single(i=>i.Operand==getDefaults);
        var setter=call.Next.Operand as MethodReference;
        if(setter==null || setter.Name!="set_LoadedGameFolderPath")
            throw new Exception("Unexpected tutorial slot selection");
        // Stack on entry: setter receiver, getter receiver.
        il.InsertBefore(call,il.Create(OpCodes.Dup));
        il.InsertBefore(call,il.Create(OpCodes.Call,getSlot));
        // Both receiver references are the same instance. Reorder via a local.
        var slot = new VariableDefinition(module.TypeSystem.String);
        routine.Body.Variables.Add(slot);
        il.InsertBefore(call,il.Create(OpCodes.Stloc,slot));
        il.InsertAfter(call,il.Create(OpCodes.Call,open));
        il.InsertAfter(call,il.Create(OpCodes.Ldloc,slot));
        // Open receives defaults first, slot second.
        var save = module.GetType("ScheduleOne.Persistence.SaveManager").Methods.Single(m=>m.Name=="Save" && m.Parameters.Count==1);
        var code = save.Body.Instructions;
        var first = code.Single(i=>Equals(i.Operand,"Can't save during tutorial"));
        var last = code.Single(i=>Equals(i.Operand,"DevSave"));
        var start = code.Take(code.IndexOf(first)).Last(i=>i.Operand is MethodReference m && m.Name=="get_IsTutorial").Previous;
        var end = code.Skip(code.IndexOf(last)).First(i=>i.OpCode==OpCodes.Stfld);
        if(start.OpCode!=OpCodes.Call || !Equals(end.Next.Operand,"Saving game to "))
            throw new Exception("Unrecognized SaveManager");
        // Keep host, loaded slot and concurrent save guards. Retain all branch targets.
        for(var i=start;i!=end.Next;i=i.Next) { i.OpCode=OpCodes.Nop; i.Operand=null; }
        module.Write(args[2]);
    }
}
