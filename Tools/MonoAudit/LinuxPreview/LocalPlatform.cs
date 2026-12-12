using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Only used on private standalone copies. Leave the desktop installation, Steam
// account state and multiplayer authentication unchanged. The local game already
// supports a disconnected platform service and a TempPlayer save namespace.
class LocalPlatform
{
    static bool Calls(Instruction i, string type, string name) =>
        i.Operand is MethodReference m && m.Name == name && m.DeclaringType.FullName == type;

    static void Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (var dir in args.Skip(3)) resolver.AddSearchDirectory(dir);
        var settings = new ReaderParameters {AssemblyResolver=resolver};
        using (var game=ModuleDefinition.ReadModule(args[0],settings))
        using (var bridge=ModuleDefinition.ReadModule(args[1],settings))
        {
            if (game.Assembly.Name.Name!="ScheduleOne.Game") throw new Exception("Unexpected project");
            var manager=game.GetType("SteamManager");
            var awake=manager.Methods.Single(m=>m.Name=="Awake");
            var code=awake.Body.Instructions;
            var keep=code.Single(i=>Calls(i,"UnityEngine.Object","DontDestroyOnLoad"));
            if(!Calls(keep.Next,"Steamworks.Packsize","Test") ||
               !code.Any(i=>Calls(i,"Steamworks.SteamAPI","Init")))
                throw new Exception("Unexpected SteamManager lifecycle");
            // Retain singleton setup. The uninitialized state selects local play.
            awake.Body.ExceptionHandlers.Clear();
            while(code.Last()!=keep) code.RemoveAt(code.Count-1);
            code.Add(Instruction.Create(OpCodes.Ret));

            var keyboard=game.GetType("ScheduleOne.OnScreenKeyboard");
            var native=bridge.GetType("PrivateWorld.DeviceKeyboard");
            Func<string,MethodReference> entry = name=>game.ImportReference(native.Methods.Single(m=>m.Name==name));
            var available=keyboard.Methods.Single(m=>m.Name=="IsOSKAvailable");
            available.Body=new MethodBody(available);
            available.Body.Instructions.Add(Instruction.Create(OpCodes.Call,entry("Available")));
            available.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
            var hide=keyboard.Methods.Single(m=>m.Name=="Hide");
            hide.Body.Instructions.Single(i=>Calls(i,"Steamworks.SteamUtils","DismissGamepadTextInput")).Operand=entry("Dismiss");
            var show=keyboard.Methods.Single(m=>m.Name=="Show");
            var il=show.Body.GetILProcessor();
            var first=show.Body.Instructions.Single(i=>i.Operand is FieldReference f && f.Name=="s_onGamepadTextInputDismissed" && i.OpCode==OpCodes.Ldsfld);
            var end=show.Body.Instructions.Single(i=>Calls(i,"Steamworks.SteamUtils","ShowGamepadTextInput"));
            // Reuse the game's normal open/close state and exit listeners.
            while(first.Next!=end) il.Remove(first.Next);
            first.OpCode=OpCodes.Ldarg_0;
            first.Operand=null;
            foreach(var p in show.Parameters.Skip(1)) il.InsertBefore(end,il.Create(OpCodes.Ldarg,p));
            il.InsertBefore(end,il.Create(OpCodes.Ldnull));
            il.InsertBefore(end,il.Create(OpCodes.Ldftn,keyboard.Methods.Single(m=>m.Name=="OnHide")));
            il.InsertBefore(end,il.Create(OpCodes.Newobj,game.ImportReference(typeof(Action).GetConstructors().Single())));
            end.Operand=entry("Open");
            game.Write(args[2]);
            Console.WriteLine("Local platform selected, device keyboard connected");
        }
    }
}
