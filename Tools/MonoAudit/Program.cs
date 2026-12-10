using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;

if (args.Length != 1 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine("Usage: MonoAudit <private extracted Schedule I game directory>");
    return 2;
}

string root = Path.GetFullPath(args[0]);
string managed = Path.Combine(root, "Schedule I_Data", "Managed");
string[] required =
{
    "Schedule I.exe", "UnityPlayer.dll", "MonoBleedingEdge",
    "Schedule I_Data/Managed/Assembly-CSharp.dll",
    "Schedule I_Data/Managed/Assembly-CSharp-firstpass.dll"
};
foreach (var path in required)
{
    if (Path.Exists(Path.Combine(root, path)))
        continue;
    Console.Error.WriteLine($"Missing Mono input: {path}");
    return 2;
}

var assemblies = new List<object>();
var nativeImages = new List<object>();
var gameBodyCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
var failures = new List<object>();
foreach (string file in Directory.EnumerateFiles(root, "*", new EnumerationOptions
{
    RecurseSubdirectories = true,
    AttributesToSkip = FileAttributes.ReparsePoint
}).OrderBy(file => file, StringComparer.Ordinal))
{
    if (!Path.GetExtension(file).Equals(".dll", StringComparison.OrdinalIgnoreCase) &&
        !Path.GetExtension(file).Equals(".exe", StringComparison.OrdinalIgnoreCase))
        continue;

    string path = Path.GetRelativePath(root, file);
    try
    {
        using var stream = File.OpenRead(file);
        using var pe = new PEReader(stream);
        string machine = pe.PEHeaders.CoffHeader.Machine.ToString();
        if (!pe.HasMetadata)
        {
            nativeImages.Add(new { path, machine, format = pe.PEHeaders.PEHeader?.Magic.ToString() });
            continue;
        }

        var reader = pe.GetMetadataReader();
        if (!reader.IsAssembly)
        {
            failures.Add(new { path, error = "Managed module has no assembly manifest." });
            continue;
        }

        int ilBodies = 0;
        var pinvokes = new SortedSet<string>(StringComparer.Ordinal);
        int internalCalls = 0;
        foreach (var handle in reader.MethodDefinitions)
        {
            var method = reader.GetMethodDefinition(handle);
            if ((method.ImplAttributes & MethodImplAttributes.CodeTypeMask) == MethodImplAttributes.IL &&
                method.RelativeVirtualAddress != 0 &&
                pe.GetMethodBody(method.RelativeVirtualAddress).GetILReader().Length != 0)
                ilBodies++;
            if ((method.ImplAttributes & MethodImplAttributes.InternalCall) != 0)
                internalCalls++;
            if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0)
            {
                var import = method.GetImport();
                pinvokes.Add(reader.GetString(reader.GetModuleReference(import.Module).Name) + "!" +
                    reader.GetString(import.Name));
            }
        }
        if (Path.GetDirectoryName(file) == managed)
            gameBodyCounts[Path.GetFileName(file)] = ilBodies;
        var references = reader.AssemblyReferences.Select(handle =>
        {
            var reference = reader.GetAssemblyReference(handle);
            return new { name = reader.GetString(reference.Name), version = reference.Version.ToString() };
        }).ToArray();
        var definition = reader.GetAssemblyDefinition();
        assemblies.Add(new
        {
            path, machine, name = reader.GetString(definition.Name),
            version = definition.Version.ToString(), flags = pe.PEHeaders.CorHeader?.Flags.ToString(),
            types = reader.TypeDefinitions.Count, methods = reader.MethodDefinitions.Count,
            ilBodies, internalCalls, references, pinvokes
        });
    }
    catch (Exception error) when (error is IOException or BadImageFormatException)
    {
        failures.Add(new { path, error = error.Message });
    }
}

Console.WriteLine(JsonSerializer.Serialize(new { assemblies, nativeImages, failures },
    new JsonSerializerOptions { WriteIndented = true }));
bool hasGameplay = new[] { "Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll" }
    .All(name => gameBodyCounts.TryGetValue(name, out int count) && count > 0);
return hasGameplay && failures.Count == 0 ? 0 : 1;
