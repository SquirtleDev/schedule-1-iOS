using System; using System.IO; using Mono.Cecil;
class ListTypes { static void Main(string[] a) { foreach (var dll in a) {
  var m = ModuleDefinition.ReadModule(dll);
  foreach (var t in m.Types) if (t.IsClass && !t.IsNested) Console.WriteLine(Path.GetFileName(dll) + "\t" + t.Namespace + "\t" + t.Name); } } }
