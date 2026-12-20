// Adapt only the private Linux preview copies. Arguments: input plugins, output staging,
// Unity Managed/UnityEngine directory, then additional assembly search paths.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class PreviewUI
{
    // A programmatic submit can have no event to consume. Keep the submit
    // callbacks and deactivation, then consume a real input event exactly once.
    static bool GuardSubmit(ModuleDefinition tmp)
    {
        var submit=tmp.GetType("TMPro.TMP_InputField").Methods.Single(m=>m.Name=="OnSubmit");
        var use=submit.Body.Instructions.Single(i=>i.OpCode==OpCodes.Callvirt &&
            i.Operand is MethodReference call && call.FullName=="System.Void UnityEngine.EventSystems.AbstractEventData::Use()");
        var load=use.Previous;
        if(load.OpCode!=OpCodes.Ldarg_1 || use.Next.OpCode!=OpCodes.Ret)
            throw new InvalidDataException("Unexpected TMP submit handler");
        if(load.Previous.OpCode==OpCodes.Brfalse && load.Previous.Operand==use.Next) return false;
        var il=submit.Body.GetILProcessor();
        il.InsertBefore(load,il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(load,il.Create(OpCodes.Brfalse,use.Next));
        return true;
    }

    static void Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (var dir in args.Where((v,i)=>i!=1)) resolver.AddSearchDirectory(dir);
        var rp = new ReaderParameters { AssemblyResolver=resolver };
        if(args[0]=="--submit")
        {
            using(var target=ModuleDefinition.ReadModule(args[1],rp))
            {
                if(!GuardSubmit(target)) { File.Copy(args[1],args[2],true); return; }
                target.Write(args[2]);
            }
            return;
        }
        var core = ModuleDefinition.ReadModule(Path.Combine(args[2],"UnityEngine.CoreModule.dll"),rp);
        var graphics = core.GetType("UnityEngine.SystemInfo").Methods.Single(x=>x.Name=="get_graphicsDeviceType");
        int nullDevice = Convert.ToInt32(graphics.ReturnType.Resolve().Fields.Single(f=>f.Name=="Null").Constant);
        var game = ModuleDefinition.ReadModule(Path.Combine(args[0],"ScheduleOne.Game.dll"),rp);
        var cursor = game.GetType("ScheduleOne.PlayerScripts.CursorManager");
        var calls = cursor.Methods.Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions)
            .Where(i=>i.OpCode==OpCodes.Call && i.Operand is MethodReference r && r.DeclaringType.FullName=="UnityEngine.Cursor" && r.Name=="SetCursor").ToArray();
        if (calls.Length==0 || cursor.Methods.Any(m=>m.Name=="PreviewSetCursor")) throw new InvalidDataException("Unexpected cursor code");
        var set = (MethodReference)calls.First().Operand;
        if(calls.Any(i=>((MethodReference)i.Operand).FullName!=set.FullName)) throw new InvalidDataException("Cursor overload");
        var wrapper = new MethodDefinition("PreviewSetCursor",MethodAttributes.Static|MethodAttributes.Private,game.TypeSystem.Void);
        cursor.Methods.Add(wrapper);
        foreach(var p in set.Parameters) wrapper.Parameters.Add(new ParameterDefinition(p.ParameterType));
        var il = wrapper.Body.GetILProcessor();
        var done = il.Create(OpCodes.Ret);
        il.Emit(OpCodes.Call,game.ImportReference(graphics));
        il.Emit(OpCodes.Ldc_I4,nullDevice);
        il.Emit(OpCodes.Beq,done);
        foreach(var p in wrapper.Parameters) il.Emit(OpCodes.Ldarg,p);
        il.Emit(OpCodes.Call,set);
        il.Append(done);
        foreach(var call in calls) call.Operand=wrapper;
        // The recovered player DLL's RequireComponent attribute fails to resolve in the editor.
        // Include CanvasRenderer explicitly in the new caret's component array.
        var tmp = ModuleDefinition.ReadModule(Path.Combine(args[0],"Unity.TextMeshPro.dll"),rp);
        GuardSubmit(tmp);
        var enable = tmp.GetType("TMPro.TMP_InputField").Methods.Single(m=>m.Name=="OnEnable");
        var caret = enable.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="Caret");
        var size=caret.Next;
        var token=size.Next.Next.Next.Next;
        if(size.OpCode!=OpCodes.Ldc_I4_1 || size.Next.OpCode!=OpCodes.Newarr || token.OpCode!=OpCodes.Ldtoken ||
           ((TypeReference)token.Operand).Name!="TMP_SelectionCaret" || token.Next.Next.OpCode!=OpCodes.Stelem_Ref)
            throw new InvalidDataException("Unexpected TMP caret construction");
        size.OpCode=OpCodes.Ldc_I4_2;
        il=enable.Body.GetILProcessor();
        var before=size.Next.Next;
        il.InsertBefore(before,il.Create(OpCodes.Dup));
        before.Next.OpCode=OpCodes.Ldc_I4_1;
        il.InsertBefore(before,il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(before,il.Create(OpCodes.Ldtoken,tmp.GetTypeReferences().First(t=>t.FullName=="UnityEngine.CanvasRenderer")));
        il.InsertBefore(before,il.Create(OpCodes.Call,(MethodReference)token.Next.Operand));
        il.InsertBefore(before,il.Create(OpCodes.Stelem_Ref));
        Directory.CreateDirectory(args[1]);
        game.Write(Path.Combine(args[1],"ScheduleOne.Game.dll"));
        tmp.Write(Path.Combine(args[1],"Unity.TextMeshPro.dll"));
        Console.WriteLine("Guarded cursor calls: "+calls.Length+"; added caret renderer");
    }
}
