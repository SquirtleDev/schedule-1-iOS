using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

class FixProperties {
    static void Main(string[] args) {
        var resolver=new DefaultAssemblyResolver();
        foreach(var path in args.Skip(2)) resolver.AddSearchDirectory(path);
        using(var mod=ModuleDefinition.ReadModule(args[0],new ReaderParameters{AssemblyResolver=resolver})) {
            bool changed=OfflineEvents.Install(mod);
            // Unity editor sidecars can otherwise make an old directory-format save
            // look like a collection of JSON files and bypass legacy migration.
            var files=mod.GetType("ScheduleOne.Persistence.Loaders.Loader").Methods.Single(m=>m.Name=="GetFiles");
            if(!files.Body.Instructions.Any(i=>i.Operand as string==".meta")) {
                var append=files.Body.Instructions.Single(i=>i.OpCode==OpCodes.Newobj &&
                    ((MethodReference)i.Operand).DeclaringType.FullName=="System.IO.FileInfo");
                var top=append.Previous.Previous.Previous.Previous;
                if(top.OpCode!=OpCodes.Ldloc_0 || append.Next.Next.OpCode!=OpCodes.Ldloc_2)
                    throw new InvalidOperationException("Unexpected file loop");
                var ops=files.Body.GetILProcessor();
                var filter=ops.Create(OpCodes.Ldloc_1);
                ops.InsertBefore(top,filter);
                ops.InsertBefore(top,ops.Create(OpCodes.Ldloc_2));
                ops.InsertBefore(top,ops.Create(OpCodes.Ldelem_Ref));
                ops.InsertBefore(top,ops.Create(OpCodes.Ldstr,".meta"));
                ops.InsertBefore(top,ops.Create(OpCodes.Callvirt,mod.ImportReference(typeof(string).GetMethod("EndsWith",new[]{typeof(string)}))));
                ops.InsertBefore(top,ops.Create(OpCodes.Brtrue,append.Next.Next));
                foreach(var op in files.Body.Instructions.Where(i=>i.Operand==top)) op.Operand=filter;
                changed=true;
            }
            var business=mod.GetType("ScheduleOne.Property.Business");
            if(business.BaseType.FullName!="ScheduleOne.Property.Property") throw new InvalidOperationException();
            var load=mod.GetType("ScheduleOne.Persistence.Loaders.PropertiesLoader").Methods.Single(m=>m.Name=="Load");
            var code=load.Body.Instructions;
            var candidate=code.Single(i=>i.Operand is GenericInstanceMethod m && m.Name=="TryGetComponent" &&
                m.GenericArguments[0].Name=="ApplyPropertyDefaultSave").Previous.Previous;
            if(candidate.Previous.Previous.OpCode==OpCodes.Isinst && candidate.Previous.Previous.Operand==business) {
                if(!changed) { System.IO.File.Copy(args[0],args[1]); return; }
            } else {
                if(candidate.OpCode!=OpCodes.Ldloc_S || candidate.Previous.OpCode.FlowControl!=FlowControl.Cond_Branch ||
                    candidate.Previous.Operand!=candidate.Next.Next.Next.Operand) throw new InvalidOperationException();
                // The business loader owns business defaults, even for properties shared by both lists.
                var il=load.Body.GetILProcessor();
                var next=(Instruction)candidate.Previous.Operand;
                var loop=code.Single(i=>i.OpCode==OpCodes.Br_S && i.Operand==next && i.Offset<candidate.Offset);
                loop.OpCode=OpCodes.Br;
                il.InsertBefore(candidate,il.Create(OpCodes.Ldloc_S,(VariableDefinition)candidate.Operand));
                il.InsertBefore(candidate,il.Create(OpCodes.Isinst,business));
                il.InsertBefore(candidate,il.Create(OpCodes.Brtrue,next));
            }
            mod.Write(args[1]);
            using(var check=ModuleDefinition.ReadModule(args[1]))
                foreach(var type in check.GetTypes()) foreach(var method in type.Methods.Where(m=>m.HasBody))
                    foreach(var op in method.Body.Instructions)
                        if((op.OpCode.OperandType==OperandType.ShortInlineBrTarget || op.OpCode.OperandType==OperandType.InlineBrTarget) && op.Operand==null)
                            throw new InvalidOperationException(method.FullName+" "+op);
        }
    }
}
