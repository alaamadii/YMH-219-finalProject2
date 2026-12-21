using System.Security.Cryptography;
using System.Text.Json;

namespace ProjectBrain.Application.Folders;

public static class WorkspaceChanges
{
    private sealed record Stamp(long Size, long Updated, string? Digest);
    private sealed record Snapshot(string Root, Dictionary<string, Stamp> Files);

    public static string CompareAndSave(FolderAnalysis scan, string preferencesDirectory, Guid projectId)
    {
        ArgumentNullException.ThrowIfNull(scan);
        if (scan.Warnings.Any(w => w.StartsWith("File listing limited", StringComparison.Ordinal) ||
                                   w.StartsWith("Could not list", StringComparison.Ordinal)))
            return "Partial scan. Previous snapshot retained.";
        try
        {
            var current = Capture(scan);
            Directory.CreateDirectory(preferencesDirectory);
            var path = Path.Combine(preferencesDirectory, $"snapshot-{projectId:N}.json");
            var previous = Read(path);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(stream, current);
            File.Move(temp, path, true);
            if (previous?.Files == null || previous.Root != current.Root) return "";
            var changes = new List<string>();
            foreach (var (name, stamp) in current.Files)
            {
                if (!previous.Files.TryGetValue(name, out var old) || old == null)
                    changes.Add($"Added: {name}");
                else if (old.Digest != null && stamp.Digest != null
                         ? old.Digest != stamp.Digest
                         : old.Size != stamp.Size || old.Updated != stamp.Updated)
                    changes.Add($"Modified: {name}");
            }
            foreach (var name in previous.Files.Keys.Except(current.Files.Keys, StringComparer.Ordinal))
                changes.Add($"Removed: {name}");
            if (changes.Count == 0) return "";
            return $"Since previous scan ({changes.Count} changes, showing up to 12)" + Environment.NewLine +
                   string.Join(Environment.NewLine, changes.Take(12).Select(line => line[..Math.Min(220, line.Length)]));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "Unable to compare local snapshots.";
        }
    }

    private static Snapshot? Read(string path)
    {
        if (!File.Exists(path)) return null;
        using var stream = File.OpenRead(path);
        if (stream.Length > 8_000_000) return null;
        try { return JsonSerializer.Deserialize<Snapshot>(stream); }
        catch (JsonException) { return null; }
    }

    private static Snapshot Capture(FolderAnalysis scan)
    {
        var files = new Dictionary<string, Stamp>(StringComparer.Ordinal);
        var buffer = new byte[65536];
        var hashes = 0;
        foreach (var name in scan.Paths.Take(12000))
        {
            if (Path.IsPathRooted(name) || name.Contains(':') || name.Split('/', '\\').Contains("..")) continue;
            var file = new FileInfo(Path.Combine(scan.Root, name));
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            string? digest = null;
            if (file.Length <= buffer.Length && hashes < 512)
            {
                try
                {
                    using var stream = file.OpenRead();
                    var bytes = buffer.AsSpan(0, (int)file.Length);
                    stream.ReadExactly(bytes);
                    digest = Convert.ToHexString(SHA256.HashData(bytes));
                    hashes++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Locked files still have metadata.
                }
            }
            files[name] = new(file.Length, file.LastWriteTimeUtc.Ticks, digest);
        }
        return new(scan.Root, files);
    }
}
