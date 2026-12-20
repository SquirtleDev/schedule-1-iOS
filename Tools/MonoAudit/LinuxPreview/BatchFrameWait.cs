using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Batch Editor never dispatches WaitForEndOfFrame. Keep all load predicates
// and actual service calls intact. Normal graphical players keep the original yield.
class BatchFrameWait
{
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var dir in args.Skip(2)) resolver.AddSearchDirectory(dir);
        var rp=new ReaderParameters {AssemblyResolver=resolver};
        var game=ModuleDefinition.ReadModule(args[0],rp);
        var core=ModuleDefinition.ReadModule(Path.Combine(args[2],"UnityEngine.CoreModule.dll"),rp);
        var batch=core.GetType("UnityEngine.Application").Methods.Single(m=>m.Name=="get_isBatchMode");
        var type=game.GetType("ScheduleOne.Persistence.LoadManager");
        var method=type.Methods.SingleOrDefault(m=>m.Name=="PreviewFrameWait");
        var targets=new[]{type.FullName, "ScheduleOne.FullscreenFade", "ScheduleOne.UI.LoadingScreen",
            "ScheduleOne.UI.MainMenu.MenuScreen","ScheduleOne.Persistence.SaveManager",
            "ScheduleOne.GameTime.TimeManager"};
        var waits=game.GetTypes().Where(t=>targets.Any(name=>t.FullName.StartsWith(name+"/")))
          .SelectMany(t=>t.Methods).Where(m=>m.Name=="MoveNext" && m.HasBody)
          .SelectMany(m=>m.Body.Instructions)
          .Where(i=>i.OpCode==OpCodes.Newobj && i.Operand is MethodReference r &&
             r.DeclaringType.FullName=="UnityEngine.WaitForEndOfFrame" &&
             i.Next.OpCode==OpCodes.Stfld && i.Next.Operand is FieldReference field &&
             field.FieldType.FullName=="System.Object" && field.Name=="<>2__current").ToList();
        if(waits.Count==0) throw new InvalidDataException("No matching coroutine waits");
        if(method==null)
        {
            method=new MethodDefinition("PreviewFrameWait",MethodAttributes.Static|MethodAttributes.Assembly,game.TypeSystem.Object);
            type.Methods.Add(method);
            var il=method.Body.GetILProcessor();
            var original=il.Create(OpCodes.Newobj,(MethodReference)waits[0].Operand);
            il.Emit(OpCodes.Call,game.ImportReference(batch));
            il.Emit(OpCodes.Brfalse,original);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Ret);
            il.Append(original);
            il.Emit(OpCodes.Ret);
        }
        foreach(var i in waits){i.OpCode=OpCodes.Call;i.Operand=method;}
        // The Linux null graphics backend has no X11 display for native cursors.
        // Leave the actual cursor state machine and all graphical calls intact.
        var cursor=game.GetType("ScheduleOne.PlayerScripts.CursorManager");
        var appearance=cursor.Methods.Single(x=>x.Name=="SetCursorAppearance");
        var calls=appearance.Body.Instructions.Where(i=>i.Operand is MethodReference r &&
            r.DeclaringType.FullName=="UnityEngine.Cursor" && r.Name=="SetCursor").ToArray();
        if(calls.Length>0)
        {
            var set=(MethodReference)calls[0].Operand;
            var wrapper=new MethodDefinition("PreviewCursor",MethodAttributes.Static|MethodAttributes.Private,game.TypeSystem.Void);
            cursor.Methods.Add(wrapper);
            foreach(var parameter in set.Parameters) wrapper.Parameters.Add(new ParameterDefinition(parameter.ParameterType));
            var body=wrapper.Body.GetILProcessor();
            var end=body.Create(OpCodes.Ret);
            body.Emit(OpCodes.Call,game.ImportReference(batch));
            body.Emit(OpCodes.Brtrue,end);
            foreach(var parameter in wrapper.Parameters) body.Emit(OpCodes.Ldarg,parameter);
            body.Emit(OpCodes.Call,set);
            body.Append(end);
            foreach(var call in calls) call.Operand=wrapper;
        }
        game.Write(args[1]);
        Console.WriteLine("Batch-aware startup waits: "+waits.Count);
    }
}
