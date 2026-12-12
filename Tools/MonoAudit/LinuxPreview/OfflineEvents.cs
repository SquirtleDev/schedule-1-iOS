using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Preserve the connected branches. Supply the game's local profile and forward
// native focus transitions to the existing platform events when disconnected.
static class OfflineEvents {
    public static bool Install(ModuleDefinition mod) {
        var events=mod.GetType("ScheduleOne.Platform.PlatformEvents");
        if(events.Methods.Any(m=>m.Name=="LocalFocusChanged")) return false;
        var profile=mod.GetType("ScheduleOne.Platform.PlatformUser");
        foreach(var name in new[]{"GetUserID","GetPublicPersonaName"}) {
            var getter=profile.Methods.Single(m=>m.Name==name);
            var code=getter.Body.Instructions;
            var fallback=code.Single(i=>i.Operand as string=="No platform user implementation found for this platform.");
            if(fallback.Next.Next.OpCode!=OpCodes.Ldsfld || fallback.Next.Next.Next.OpCode!=OpCodes.Ret)
                throw new InvalidOperationException(name);
            fallback.Operand="TempPlayer";
            code.Remove(fallback.Next);
            code.Remove(fallback.Next);
        }
        var focus=new MethodDefinition("LocalFocusChanged",MethodAttributes.Private|MethodAttributes.Static,mod.TypeSystem.Void);
        focus.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Boolean));
        events.Methods.Add(focus);
        var il=focus.Body.GetILProcessor();
        var invoke=mod.ImportReference(typeof(Action).GetMethod("Invoke"));
        var restored=il.Create(OpCodes.Ldsfld,events.Fields.Single(f=>f.Name=="OnOverlayDeactivated"));
        var test=il.Create(OpCodes.Dup);
        var call=il.Create(OpCodes.Callvirt,invoke);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Brtrue,restored);
        il.Emit(OpCodes.Ldsfld,events.Fields.Single(f=>f.Name=="OnOverlayActivated"));
        il.Emit(OpCodes.Br,test);
        il.Append(restored);
        il.Append(test);
        il.Emit(OpCodes.Brtrue,call);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ret);
        il.Append(call);
        il.Emit(OpCodes.Ret);
        var init=events.Methods.Single(m=>m.Name=="InitOverlayCallback");
        var begin=init.Body.Instructions.Single(i=>i.Operand as string=="Steam not initialized, cannot register overlay callback");
        var app=mod.GetTypeReferences().Single(t=>t.FullName=="UnityEngine.Application").Resolve();
        il=init.Body.GetILProcessor();
        var ret=begin.Next.Next.Next;
        if(ret.OpCode!=OpCodes.Ret) throw new InvalidOperationException();
        while(begin.Next!=ret) il.Remove(begin.Next);
        begin.OpCode=OpCodes.Ldnull;
        begin.Operand=null;
        foreach(var method in new[]{"remove_focusChanged","add_focusChanged"}) {
            if(method=="add_focusChanged") il.InsertBefore(ret,il.Create(OpCodes.Ldnull));
            il.InsertBefore(ret,il.Create(OpCodes.Ldftn,focus));
            il.InsertBefore(ret,il.Create(OpCodes.Newobj,mod.ImportReference(typeof(Action<bool>).GetConstructors().Single())));
            il.InsertBefore(ret,il.Create(OpCodes.Call,mod.ImportReference(app.Methods.Single(m=>m.Name==method))));
        }
        return true;
    }
}
