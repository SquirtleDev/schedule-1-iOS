using System;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Applied only to the exact private input revision below. Original ZIP and menu
// operations stay in the original assembly. Its importer .meta is never changed.
internal static class PatchSavePicker
{
    private const string InputSha256 = "790ce0cfedf552e953c8a5520e2579bb21d3a0189513d2a091eb6e9ea27351ec";
    private const string Menu = "ScheduleOne.UI.MainMenu.";

    private static void Main(string[] args)
    {
        using (var sha = SHA256.Create())
        using (var input = System.IO.File.OpenRead(args[0]))
        {
            if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant() != InputSha256)
                throw new InvalidOperationException("Unexpected gameplay DLL revision.");
        }
        using (var resolver = new DefaultAssemblyResolver())
        using (var game = ReadGame(args, resolver))
        using (var bridge = ModuleDefinition.ReadModule(args[1]))
        {
            var picker = bridge.GetType("PrivateIOS.DocumentPicker");
            PatchImport(game, game.GetType(Menu + "SaveImportButton"), Method(picker, "ImportZip"));
            PatchExport(game, game.GetType(Menu + "SaveExportButton"), Method(picker, "ExportZip"));
            RemoveDesktopBackend(game);
            game.Write(args[2]);
        }
        using (var result = ModuleDefinition.ReadModule(args[2]))
        {
            if (!result.AssemblyReferences.Any(reference => reference.Name == "PrivateIOS.SavePicker") ||
                result.AssemblyReferences.Any(reference => reference.Name == "System.Windows.Forms" ||
                                                          reference.Name == "Ookii.Dialogs") ||
                result.ModuleReferences.Any(reference => reference.Name.Equals("user32.dll", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("The private output retains desktop save-picker dependencies.");
        }
        Console.WriteLine("PRIVATE_SAVE_PICKER_PATCHED import=1 export=1 desktopReferences=0");
    }

    private static ModuleDefinition ReadGame(string[] args, DefaultAssemblyResolver resolver)
    {
        resolver.AddSearchDirectory(System.IO.Path.GetDirectoryName(args[0]));
        foreach (var directory in args.Skip(3))
            resolver.AddSearchDirectory(directory);
        return ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = resolver });
    }

    private static MethodDefinition Method(TypeDefinition type, string name)
    {
        return type.Methods.Single(method => method.Name == name);
    }

    private static Instruction CallTo(MethodDefinition method, string name)
    {
        return method.Body.Instructions.Single(instruction => instruction.OpCode == OpCodes.Call &&
            instruction.Operand is MethodReference reference && reference.Name == name);
    }

    private static MethodReference DelegateConstructor(ModuleDefinition game, TypeReference action,
                                                       params TypeReference[] arguments)
    {
        var type = new GenericInstanceType(game.ImportReference(action.GetElementType()));
        foreach (var argument in arguments)
            type.GenericArguments.Add(argument);
        var constructor = new MethodReference(".ctor", game.TypeSystem.Void, type) { HasThis = true };
        constructor.Parameters.Add(new ParameterDefinition(game.TypeSystem.Object));
        constructor.Parameters.Add(new ParameterDefinition(game.TypeSystem.IntPtr));
        return constructor;
    }

    private static void PatchImport(ModuleDefinition game, TypeDefinition type, MethodDefinition picker)
    {
        var click = Method(type, "Clicked");
        var continuation = new MethodDefinition("OnIOSSaveSelected", MethodAttributes.Private, game.TypeSystem.Void);
        continuation.Parameters.Add(new ParameterDefinition("zipPath", ParameterAttributes.None, game.TypeSystem.String));
        type.Methods.Add(continuation);

        // Move the original continuation intact, including branches, locals and
        // menu transition. The only change is where the returned path comes from.
        var split = CallTo(click, "ShowOpenFileDialog");
        continuation.Body = new MethodBody(continuation) { InitLocals = click.Body.InitLocals };
        foreach (var variable in click.Body.Variables)
            continuation.Body.Variables.Add(new VariableDefinition(variable.VariableType));
        var tail = click.Body.Instructions.SkipWhile(instruction => instruction != split).Skip(1).ToArray();
        if (tail[0].OpCode != OpCodes.Stloc_0 || click.Body.HasExceptionHandlers)
            throw new InvalidOperationException("Unexpected import continuation.");
        var receive = continuation.Body.GetILProcessor();
        receive.Emit(OpCodes.Ldarg_1);
        foreach (var instruction in tail)
            receive.Append(instruction);

        var write = Reset(click);
        write.Emit(OpCodes.Ldarg_0);
        write.Emit(OpCodes.Ldftn, continuation);
        write.Emit(OpCodes.Newobj, DelegateConstructor(game, picker.Parameters[0].ParameterType, game.TypeSystem.String));
        write.Emit(OpCodes.Call, game.ImportReference(picker));
        write.Emit(OpCodes.Ret);
        Unsupported(game, Method(type, "ShowOpenFileDialog"));
    }

    private static void PatchExport(ModuleDefinition game, TypeDefinition type, MethodDefinition picker)
    {
        var click = Method(type, "Clicked");
        var original = click.Body.Instructions.ToArray();
        var slotLoad = original.Single(instruction => instruction.OpCode == OpCodes.Ldsfld &&
            instruction.Operand is FieldReference field && field.Name == "SaveGames");
        var show = CallTo(click, "ShowSaveFileDialog");
        var zip = CallTo(click, "ZipSaveFolder");
        var savePath = (FieldReference)zip.Previous.Previous.Operand;
        var variables = click.Body.Variables;
        var write = Reset(click);
        write.Body.Variables.Add(new VariableDefinition(variables[0].VariableType));
        write.Body.Variables.Add(new VariableDefinition(game.TypeSystem.String));
        write.Body.InitLocals = true;

        // Retain the game's own slot selection and filename sanitization.
        foreach (var instruction in original.SkipWhile(instruction => instruction != slotLoad)
                                           .TakeWhile(instruction => instruction != show))
            write.Append(instruction);
        write.Emit(OpCodes.Stloc_1);
        write.Emit(OpCodes.Ldloc_0);
        write.Emit(OpCodes.Ldfld, savePath);
        write.Emit(OpCodes.Ldloc_1);
        write.Emit(OpCodes.Ldnull);
        write.Emit(OpCodes.Ldftn, Method(type, "ZipSaveFolder"));
        write.Emit(OpCodes.Newobj, DelegateConstructor(game, picker.Parameters[2].ParameterType,
                                                     game.TypeSystem.String, game.TypeSystem.String));
        write.Emit(OpCodes.Call, game.ImportReference(picker));
        write.Emit(OpCodes.Ret);
        Unsupported(game, Method(type, "ShowSaveFileDialog"));
    }

    private static ILProcessor Reset(MethodDefinition method)
    {
        method.Body = new MethodBody(method);
        return method.Body.GetILProcessor();
    }

    private static void Unsupported(ModuleDefinition game, MethodDefinition method)
    {
        var write = Reset(method);
        var type = new TypeReference("System", "PlatformNotSupportedException", game, game.TypeSystem.CoreLibrary);
        var constructor = new MethodReference(".ctor", game.TypeSystem.Void, type) { HasThis = true };
        constructor.Parameters.Add(new ParameterDefinition(game.TypeSystem.String));
        write.Emit(OpCodes.Ldstr, "This desktop-only file dialog is unavailable in the iOS player.");
        write.Emit(OpCodes.Newobj, constructor);
        write.Emit(OpCodes.Throw);
    }

    private static void RemoveDesktopBackend(ModuleDefinition game)
    {
        var facade = game.GetType("SFB.StandaloneFileBrowser");
        foreach (var method in facade.Methods.Where(method => method.IsStatic && !method.IsConstructor))
            Unsupported(game, method);
        Reset(Method(facade, ".cctor")).Emit(OpCodes.Ret);
        game.Types.Remove(game.GetType("SFB.StandaloneFileBrowserWindows"));
        game.Types.Remove(game.GetType("SFB.WindowWrapper"));
        foreach (var reference in game.AssemblyReferences.Where(reference => reference.Name == "System.Windows.Forms" ||
                                                                           reference.Name == "Ookii.Dialogs").ToArray())
            game.AssemblyReferences.Remove(reference);
        foreach (var module in game.ModuleReferences.Where(module => module.Name.Equals("user32.dll",
                                                                                         StringComparison.OrdinalIgnoreCase)).ToArray())
            game.ModuleReferences.Remove(module);
    }
}
