using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// The native game returns a locked gamepad reticle from GetPointerPosition when
// the last action came from a pad. Use the actual cursor finger during a drag.
class PatchDevicePointer
{
    static void Main(string[] args)
    {
        using var resolver=new DefaultAssemblyResolver();
        foreach(var path in args.Skip(2)) resolver.AddSearchDirectory(path);
        using var module=ModuleDefinition.ReadModule(args[0],new ReaderParameters{AssemblyResolver=resolver});
        var input=module.GetType("ScheduleOne.GameInput");
        if(input.Fields.Any(f=>f.Name=="DevicePointerDown")) throw new Exception("Already installed");
        var flags=FieldAttributes.Static|FieldAttributes.Public;
        var active=new FieldDefinition("DevicePointerDown",flags,module.TypeSystem.Boolean);
        var position=new FieldDefinition("DevicePointerPosition",flags,
            input.Methods.Single(m=>m.Name=="GetPointerPosition").ReturnType);
        input.Fields.Add(active);
        input.Fields.Add(position);
        foreach(var name in new[]{"GetPointerPosition","get_MousePosition"})
        {
            var method=input.Methods.Single(m=>m.Name==name);
            if(method.ReturnType.FullName!="UnityEngine.Vector3" || !method.IsStatic)
                throw new Exception("Unexpected pointer method");
            var il=method.Body.GetILProcessor();
            var first=method.Body.Instructions[0];
            il.InsertBefore(first,il.Create(OpCodes.Ldsfld,active));
            il.InsertBefore(first,il.Create(OpCodes.Brfalse,first));
            il.InsertBefore(first,il.Create(OpCodes.Ldsfld,position));
            il.InsertBefore(first,il.Create(OpCodes.Ret));
        }
        // Keep loading image fades and waits moving when the game clock is paused.
        var time=module.GetTypeReferences().First(t=>t.FullName=="UnityEngine.Time").Resolve();
        var delta=module.ImportReference(time.Methods.Single(m=>m.Name=="get_unscaledDeltaTime"));
        var wait=module.ImportReference(time.Module.GetType("UnityEngine.WaitForSecondsRealtime")
            .Methods.Single(m=>m.IsConstructor && !m.IsStatic && m.Parameters.Count==1));
        foreach(var type in module.GetTypes().Where(t=>t.FullName.StartsWith("ScheduleOne.UI.LoadingScreen/")))
        foreach(var method in type.Methods.Where(m=>m.HasBody))
        foreach(var i in method.Body.Instructions)
        {
            if(!(i.Operand is MethodReference call)) continue;
            if(call.FullName=="System.Single UnityEngine.Time::get_deltaTime()") i.Operand=delta;
            if(call.FullName=="System.Void UnityEngine.WaitForSeconds::.ctor(System.Single)") i.Operand=wait;
        }
        module.Write(args[1]);
    }
}
