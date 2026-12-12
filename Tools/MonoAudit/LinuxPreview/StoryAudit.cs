using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

class StoryAudit {
    static IEnumerable<string> Members(ModuleDefinition mod) {
        foreach(var t in mod.GetTypes()) {
            yield return t.FullName;
            foreach(var m in t.Methods.Where(x=>x.HasBody && x.Body.Instructions.Count>2))
                yield return m.FullName;
        }
    }
    static int Main(string[] args) {
        var source=ModuleDefinition.ReadModule(args[0]);
        var port=new HashSet<string>(args.Skip(1).SelectMany(path=>Members(ModuleDefinition.ReadModule(path))));
        int failures=0;
        foreach(var group in source.GetTypes().Where(t=>t.Namespace.StartsWith("ScheduleOne."))
                .GroupBy(t=>t.Namespace.Split('.')[1]).OrderBy(g=>g.Key)) {
            var members=group.SelectMany(t=>new[]{t.FullName}.Concat(t.Methods
                .Where(m=>m.HasBody && m.Body.Instructions.Count>2).Select(m=>m.FullName))).ToArray();
            var missing=members.Where(name=>!port.Contains(name)).ToList();
            Console.WriteLine($"{group.Key} {members.Length} missing_or_shortened {missing.Count}");
            foreach(var name in missing) Console.WriteLine("  "+name);
            failures+=missing.Count;
        }
        return failures>0?1:0;
    }
}
