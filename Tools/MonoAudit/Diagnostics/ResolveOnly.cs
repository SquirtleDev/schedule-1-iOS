using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public class ResolveOnly
{
    public static int Main(string[] args)
    {
        var roles = new Dictionary<string, string>();
        var missing = new SortedSet<string>();
        var roots = args.Skip(1).Concat(new[] { args[0] }).ToArray();
        AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve += delegate(object sender, ResolveEventArgs request)
        {
            var name = new AssemblyName(request.Name);
            var filename = name.Name + ".dll";
            foreach (var dir in roots)
            {
                var path = Path.Combine(dir, filename);
                if (!File.Exists(path))
                    continue;
                var candidate = AssemblyName.GetAssemblyName(path);
                if (candidate.FullName != name.FullName)
                    continue;
                roles[name.Name] = dir == args[0] ? "original" : "ios-module";
                return Assembly.ReflectionOnlyLoadFrom(path);
            }
            missing.Add(name.FullName);
            return null;
        };
        int failures = 0;
        foreach (var name in new[] { "Assembly-CSharp-firstpass.dll", "Assembly-CSharp.dll" })
        {
            var game = Assembly.ReflectionOnlyLoadFrom(Path.Combine(args[0], name));
            try
            {
                Console.WriteLine(name + ": " + game.GetTypes().Length + " types loaded");
            }
            catch (ReflectionTypeLoadException error)
            {
                failures++;
                Console.WriteLine(name + ": " + error.Types.Count(type => type != null) +
                    " loaded, " + error.LoaderExceptions.Length + " loader errors");
                foreach (var group in error.LoaderExceptions.GroupBy(e => e.GetType().Name))
                    Console.WriteLine("  " + group.Key + " = " + group.Count());
            }
        }
        foreach (var status in roles.GroupBy(kv => kv.Value))
            Console.WriteLine(status.Key + ": " + status.Count() + " assemblies resolved");
        foreach (var name in missing)
            Console.WriteLine("Missing exact assembly identity: " + name);
        return failures == 0 ? 0 : 1;
    }
}
