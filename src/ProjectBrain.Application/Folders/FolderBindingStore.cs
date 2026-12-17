using System.Text.Json;

namespace ProjectBrain.Application.Folders;

public sealed class FolderBindingStore(string storageDirectory)
{
    private readonly string _path = Path.Combine(storageDirectory, "project-folders.json");

    public string? GetFolder(Guid projectId) => Read().GetValueOrDefault(projectId);

    public Guid? FindProject(string folder)
    {
        var normalized = Normalize(folder);
        return Find(Read(), normalized);
    }

    public async Task<Guid> ResolveAsync(string folder, Func<Guid?, Task<Guid>> selectProject)
    {
        ArgumentNullException.ThrowIfNull(selectProject);
        var normalized = Normalize(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        using var writeLock = new FileStream(_path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        var bindings = Read();
        var existing = Find(bindings, normalized);
        var selected = await selectProject(existing);
        if (selected == Guid.Empty) throw new InvalidOperationException("Project ID required.");
        if (existing == selected) return selected;
        if (existing.HasValue) bindings.Remove(existing.Value);
        bindings[selected] = normalized;
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(bindings));
        File.Move(temporary, _path, true);
        return selected;
    }

    private static Guid? Find(Dictionary<Guid, string> bindings, string folder)
    {
        foreach (var (id, path) in bindings)
            if (Equal(path, folder)) return id;
        return null;
    }

    private Dictionary<Guid, string> Read() => File.Exists(_path)
        ? JsonSerializer.Deserialize<Dictionary<Guid, string>>(File.ReadAllText(_path)) ?? throw new InvalidDataException("Invalid folder index.")
        : [];

    private static bool Equal(string first, string second) => string.Equals(first, second,
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
