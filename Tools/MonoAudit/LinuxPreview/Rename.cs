using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
class Rename
{
    static void Main(string[] args)
    {
        string plugins = args[0];
        var map = new System.Collections.Generic.Dictionary<string, string> {
            { "Assembly-CSharp", "ScheduleOne.Game" }, { "Assembly-CSharp-firstpass", "ScheduleOne.Firstpass" } };
        var resolver = new DefaultAssemblyResolver(); resolver.AddSearchDirectory(plugins); foreach (var extra in args.Skip(1)) resolver.AddSearchDirectory(extra);
        foreach (var dll in Directory.GetFiles(plugins, "*.dll"))
        {
            AssemblyDefinition asm;
            try { asm = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(dll)), new ReaderParameters { AssemblyResolver = resolver }); }
            catch { continue; }
            bool changed = false;
            if (map.TryGetValue(asm.Name.Name, out var newName)) { asm.Name.Name = newName; asm.MainModule.Name = newName + ".dll"; changed = true; }
            foreach (var r in asm.MainModule.AssemblyReferences)
                if (map.TryGetValue(r.Name, out var rn)) { r.Name = rn; changed = true; }
            foreach (var attr in asm.CustomAttributes.Where(a => a.AttributeType.Name == "InternalsVisibleToAttribute").ToList())
                if (map.ContainsKey((string)attr.ConstructorArguments[0].Value)) asm.CustomAttributes.Remove(attr);
            if (!changed) continue;
            var outPath = map.TryGetValue(Path.GetFileNameWithoutExtension(dll), out var fn) ? Path.Combine(plugins, fn + ".dll") : dll;
            asm.Write(outPath);
            if (outPath != dll) { File.Move(dll + ".meta", outPath + ".meta"); File.Delete(dll); }
            Console.WriteLine($"rewrote {Path.GetFileName(dll)} -> {Path.GetFileName(outPath)}");
        }
    }
}
