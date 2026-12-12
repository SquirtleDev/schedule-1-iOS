using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Metal cannot read structured buffer lengths in these shaders. Bind the real count at SetBuffer.
class MetalCounts
{
    static void Patch(ModuleDefinition module, string type, string method, string binding)
    {
        var m = module.GetType(type).Methods.Single(x=>x.Name==method);
        var body=m.Body;
        var tag=body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand==binding);
        var call=body.Instructions.SkipWhile(i=>i!=tag).First(i=>i.Operand is MethodReference r && r.Name=="SetBuffer");
        var setter=(MethodReference)call.Operand;
        if(setter.DeclaringType.FullName!="UnityEngine.ComputeShader" ||
            setter.Parameters[2].ParameterType.FullName!="UnityEngine.ComputeBuffer")
            throw new InvalidOperationException("Unexpected buffer binding");
        var bufferType=setter.Parameters[2].ParameterType;
        var buffer=new VariableDefinition(bufferType);
        body.Variables.Add(buffer);
        var field=m.DeclaringType.Fields.Single(f=>f.Name==(binding=="Emitters"?"_shader":"_wetMaskShader"));
        var length=new MethodReference("get_count",module.TypeSystem.Int32,bufferType){HasThis=true};
        var setInt=new MethodReference("SetInt",module.TypeSystem.Void,setter.DeclaringType){HasThis=true};
        setInt.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        setInt.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
        var il=body.GetILProcessor();
        il.InsertBefore(call,il.Create(OpCodes.Dup));
        il.InsertBefore(call,il.Create(OpCodes.Stloc,buffer));
        var next=call.Next;
        foreach(var i in new[]{il.Create(OpCodes.Ldarg_0),il.Create(OpCodes.Ldfld,field),
            il.Create(OpCodes.Ldstr,"_"+binding+"Count"),il.Create(OpCodes.Ldloc,buffer),
            il.Create(OpCodes.Callvirt,length),il.Create(OpCodes.Callvirt,setInt)})
            il.InsertBefore(next,i);
        Console.WriteLine("Bound "+binding+" count");
    }
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var dir in args.Skip(2)) resolver.AddSearchDirectory(dir);
        using(var module=ModuleDefinition.ReadModule(args[0],new ReaderParameters{AssemblyResolver=resolver}))
        {
            Patch(module,"ScheduleOne.Heatmap.HeatmapManager","DispatchHeatmap","Emitters");
            Patch(module,"ScheduleOne.Weather.MaskController","RunWetMaskShader","VolumeOrigins");
            module.Write(args[1]);
        }
    }
}
