// Adapt only the private Linux preview copies. Arguments: input plugins, output staging,
// Unity Managed/UnityEngine directory, then additional assembly search paths.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class PreviewUI
{
    static void Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (var dir in args.Where((v,i)=>i!=1)) resolver.AddSearchDirectory(dir);
        var rp = new ReaderParameters { AssemblyResolver=resolver };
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
