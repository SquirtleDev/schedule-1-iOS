// Extract the two effect namespaces that shipped inside the game's URP.
// Keep the original plugin GUID for the extracted scripts. Stock URP scripts
// must already have been mapped to their package GUIDs by remap.py.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
class SplitEffects
{
    static bool Effect(TypeReference t) => t != null &&
        (t.FullName.StartsWith("Beautify.Universal.") || t.FullName.StartsWith("VolumetricFogAndMist2."));
    static bool Stock(TypeReference t) => t != null && t.FullName.StartsWith("UnityEngine.Rendering.Universal.");
    static ModuleDefinition output, stock;
    static TypeReference Map(TypeReference t)
    {
        if (t is ByReferenceType b) return new ByReferenceType(Map(b.ElementType));
        if (t is ArrayType a && Stock(a.ElementType)) return new ArrayType(Map(a.ElementType),a.Rank);
        if (t is GenericInstanceType g)
        {
            for(int i=0;i<g.GenericArguments.Count;i++) g.GenericArguments[i]=Map(g.GenericArguments[i]);
            return g;
        }
        if (!Stock(t)) return t;
        var found=stock.GetType(t.FullName) ?? throw new Exception(t.FullName);
        return output.ImportReference(found);
    }
    static void Fix(MethodReference m)
    {
        m.ReturnType=Map(m.ReturnType);
        foreach (var p in m.Parameters) p.ParameterType=Map(p.ParameterType);
    }
    static object Operand(object o)
    {
        if (o is TypeReference type) return Map(type);
        if (o is GenericInstanceMethod g)
        {
            for(int i=0;i<g.GenericArguments.Count;i++) g.GenericArguments[i]=Map(g.GenericArguments[i]);
            Operand(g.ElementMethod);
            return g;
        }
        if (!(o is MemberReference r)) return o;
        if (Stock(r.DeclaringType))
        {
            var owner=stock.GetType(r.DeclaringType.FullName);
            if(r is MethodReference)
                return output.ImportReference(owner.Methods.Single(x=>x.FullName==r.FullName));
            return output.ImportReference(owner.Fields.Single(x=>x.FullName==r.FullName));
        }
        if (!(r is IMemberDefinition))
        {
            Map(r.DeclaringType);
            if (r is MethodReference m) Fix(m);
            if (r is FieldReference f) f.FieldType=Map(f.FieldType);
        }
        return o;
    }
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var dir in args.Skip(4)) resolver.AddSearchDirectory(dir);
        var rp=new ReaderParameters {AssemblyResolver=resolver};
        rp.ReadingMode=ReadingMode.Immediate;
        output=ModuleDefinition.ReadModule(args[0],rp);
        stock=ModuleDefinition.ReadModule(args[1],rp);
        var game=ModuleDefinition.ReadModule(args[2],rp);
        const string name="ScheduleOne.Effects";
        output.Assembly.Name.Name=name;
        output.Name=name+".dll";
        output.Assembly.CustomAttributes.Clear();
        output.CustomAttributes.Clear();
        foreach(var method in output.GetTypes().Where(Effect).SelectMany(t=>t.Methods).Where(m=>m.HasBody)) _=method.Body.Instructions.Count;
        foreach(var t in output.Types.Where(t=>!Effect(t) && t.Name!="<Module>" && t.Name!="<PrivateImplementationDetails>").ToArray())
            output.Types.Remove(t);
        foreach(var t in output.GetTypes().Where(Effect))
        {
            t.BaseType=Map(t.BaseType);
            foreach(var face in t.Interfaces) face.InterfaceType=Map(face.InterfaceType);
            foreach(var f in t.Fields) f.FieldType=Map(f.FieldType);
            foreach(var p in t.Properties) p.PropertyType=Map(p.PropertyType);
            foreach(var m in t.Methods)
            {
                Fix(m);
                if(!m.HasBody) continue;
                foreach(var v in m.Body.Variables) v.VariableType=Map(v.VariableType);
                foreach(var i in m.Body.Instructions) i.Operand=Operand(i.Operand);
            }
        }
        var reference=AssemblyNameReference.Parse(output.Assembly.Name.FullName);
        game.AssemblyReferences.Add(reference);
        foreach(var t in game.GetTypeReferences().Where(Effect)) t.Scope=reference;
        Directory.CreateDirectory(args[3]);
        output.Write(Path.Combine(args[3],output.Name));
        game.Write(Path.Combine(args[3],Path.GetFileName(args[2])));
        Console.WriteLine("Recovered "+output.Types.Count(Effect)+" top-level types");
    }
}
