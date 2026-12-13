using System;
using System.IO;

public static class TutorialStorage
{
    // Keep the main world's files and PlayTutorial flag intact for the native transition.
    public static string Open(string defaults, string slot)
    {
        if (String.IsNullOrEmpty(slot) || !Path.IsPathRooted(slot) ||
            !File.Exists(Path.Combine(slot, "Metadata.json")) ||
            Path.GetFullPath(slot) == Path.GetFullPath(defaults))
            throw new InvalidDataException("A writable game slot is required for the tutorial");
        var target = Path.Combine(slot, "TutorialProgress");
        if (Directory.Exists(target)) return target;
        var staging = target + "." + Guid.NewGuid().ToString("N");
        try {
            Copy(defaults, staging);
            Directory.Move(staging, target);
        } finally {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        return target;
    }

    static void Copy(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
            if (!file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var child in Directory.GetDirectories(source))
            Copy(child, Path.Combine(destination, Path.GetFileName(child)));
    }
}
