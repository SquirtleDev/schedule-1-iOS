// Exercise the actual generated state machine in a disposable, in-memory copy.
// Substitute only the disk lookup, to exercise both outcomes without a device save.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;
class RecoveryCheck
{
    static int calls;
    static void Received(object unused) { calls++; }
    static void Missing() { calls+=10; }
    static void Main(string[] args)
    {
        var resolver=new DefaultAssemblyResolver();
        foreach(var dir in Environment.GetEnvironmentVariable("MONO_PATH").Split(Path.PathSeparator)) resolver.AddSearchDirectory(dir);
        using(var mod=ModuleDefinition.ReadModule(args[0],new ReaderParameters{AssemblyResolver=resolver}))
        using(var stream=new MemoryStream())
        {
            var lookup=mod.GetType("ScheduleOne.PlayerScripts.PlayerManager").Methods.Single(x=>x.Name=="TryGetPlayerData" && x.Parameters.Count==3);
            lookup.Body=new Mono.Cecil.Cil.MethodBody(lookup);
            var il=lookup.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ret);
            mod.Write(stream);
            var asm=Assembly.Load(stream.ToArray());
            var manager=asm.GetType("ScheduleOne.PlayerScripts.PlayerManager");
            var closure=manager.GetNestedType("<>c__DisplayClass38_0",BindingFlags.NonPublic);
            var loaded=manager.GetField("_playersDataLoaded",BindingFlags.NonPublic|BindingFlags.Instance);
            foreach(bool host in new[]{true,false})
            foreach(bool early in new[]{true,false})
            {
                calls=0;
                var state=Activator.CreateInstance(closure);
                object player=FormatterServices.GetUninitializedObject(manager);
                closure.GetField("<>4__this").SetValue(state,player);
                closure.GetField("isHost").SetValue(state,host);
                closure.GetField("onFailure").SetValue(state,(Action)Missing);
                var success=closure.GetField("onSuccess");
                success.SetValue(state,Delegate.CreateDelegate(success.FieldType,typeof(RecoveryCheck).GetMethod("Received",BindingFlags.Static|BindingFlags.NonPublic)));
                if(early)
                {
                    var iter=(IEnumerator)closure.GetMethod("<TryGetPlayerData>g__Routine|0",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Invoke(state,null);
                    if(!iter.MoveNext() || calls!=0) throw new Exception("No wait");
                    var waiting=(IEnumerator)iter.Current;
                    if(!waiting.MoveNext()) throw new Exception("Ignored readiness");
                    loaded.SetValue(player,true);
                    if(waiting.MoveNext() || iter.MoveNext() || iter.MoveNext()) throw new Exception("Did not finish");
                }
                else
                {
                    loaded.SetValue(player,true);
                    closure.GetMethod("<TryGetPlayerData>g__Ready|1",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Invoke(state,null);
                }
                if(calls!=(host?1:10)) throw new Exception("Wrong callback count "+calls);
                Console.WriteLine("Passed early="+early+" found="+host);
            }
        }
    }
}
