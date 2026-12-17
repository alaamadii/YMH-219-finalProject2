namespace ProjectBrain.Application.Folders;

public sealed record FolderInsight(string Text, string Source);

public sealed record FolderAnalysis(string Root, string Phase, string[] Paths,
    FolderInsight[] Requirements, FolderInsight[] NextSteps, string[] Warnings)
{
    public string Summary => $"Folder scan · {Paths.Length:N0} files listed · {DocumentExcerpts.Count} Markdown documents with text · {Requirements.Length} requirements · {NextSteps.Length} suggested next steps";
    public IReadOnlyList<FolderInsight> DocumentExcerpts { get; init; } = [];
}

public static class ProjectFolderScanner
{
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "bin", "obj", "dist", "build", "vendor", "target", "__pycache__", "venv", "packages"
    };

    public static FolderAnalysis Scan(string folder)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
        var pending = new Queue<string>();
        pending.Enqueue(root);
        var paths = new List<string>();
        var warnings = new List<string>();
        var visited = 0;
        while (pending.TryDequeue(out var dir) && visited < 12000)
        {
            try
            {
                foreach (var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    if (++visited >= 12000) break;
                    if (entry.Name.StartsWith('.') || Ignored.Contains(entry.Name) ||
                        (entry.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden)) != 0) continue;
                    if (entry is DirectoryInfo) pending.Enqueue(entry.FullName);
                    else paths.Add(Path.GetRelativePath(root, entry.FullName).Replace('\\', '/'));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                warnings.Add($"Could not list {Path.GetRelativePath(root, dir)}.");
            }
        }
        if (visited >= 12000) warnings.Add("File listing limited to 12,000 entries.");
        paths.Sort(StringComparer.OrdinalIgnoreCase);
        var docs = paths.Where(p => p.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => Priority(Path.GetFileNameWithoutExtension(p))).ThenBy(p => p.Length).ToArray();
        var excerpts = new List<FolderInsight>();
        var requirements = new List<FolderInsight>();
        var next = new List<FolderInsight>();
        string? phase = null;
        foreach (var path in docs.Take(64))
        {
            try
            {
                var (document, truncated) = ReadText(root, path);
                if (truncated) warnings.Add($"Read only the first 32K characters of {path}.");
                if (document.Trim().Length > 0) excerpts.Add(new(document[..Math.Min(2000, document.Length)].Trim(), path));
                var lines = document.Split('\n');
                var heading = "";
                var fence = "";
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    if (line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("~~~", StringComparison.Ordinal))
                    {
                        if (fence == "") fence = line[..3];
                        else if (line.StartsWith(fence, StringComparison.Ordinal)) fence = "";
                        continue;
                    }
                    if (line.Length == 0 || fence.Length != 0) continue;
                    var source = $"{path}:{i + 1}";
                    var content = line.TrimStart('#', '-', '*', ' ').Trim();
                    if (line.StartsWith('#')) { heading = content; continue; }
                    if (phase == null && (Starts(content, "phase:", "current phase:", "stage:", "المرحلة:", "aşama:") ||
                        Starts(heading, "current phase", "current stage", "المرحلة الحالية", "mevcut aşama")))
                        phase = $"{Shorten(content)} ({source})";
                    if (content.StartsWith("[x]", StringComparison.OrdinalIgnoreCase)) continue;
                    if (content.StartsWith("[ ]", StringComparison.Ordinal)) Add(next, content[3..].Trim(), source);
                    else if (Starts(content, "next:", "todo:", "التالي:", "sonraki:") ||
                        Starts(heading, "next", "todo", "upcoming", "pending", "remaining", "backlog", "الخطو", "sonraki"))
                        Add(next, content, source);
                    else if (Starts(heading, "requirement", "scope", "feature", "متطلبات", "المتطلبات", "gereksinim") ||
                        Starts(content, "requirement:", "must ", "يجب")) Add(requirements, content, source);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                warnings.Add($"Could not read {path}.");
            }
        }
        if (docs.Length > 64) warnings.Add("Read the first 64 prioritized Markdown documents.");
        if (docs.Length == 0) warnings.Add("No Markdown documents found.");
        if (next.Count == 0 && docs.Length > 0)
            next.Add(new($"Review {docs[0]} and record the next implementation task.", docs[0]));
        return new(root, phase ?? "No explicit phase found", paths.ToArray(), requirements.ToArray(), next.ToArray(), warnings.ToArray())
        { DocumentExcerpts = excerpts };
    }

    public static IEnumerable<string> SuggestedPaths(FolderAnalysis folder, string goal)
    {
        var terms = goal.Split([' ', '/', '.', '-', '_', ':', ',', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length >= 3).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return folder.Paths.Select(path => (Path: path, Rank: terms.Count(term => path.Contains(term, StringComparison.OrdinalIgnoreCase))))
            .Where(match => match.Rank > 0).OrderByDescending(match => match.Rank).ThenBy(match => match.Path.Length)
            .Take(4).Select(match => match.Path);
    }

    public static string ReadPreview(FolderAnalysis folder, string path)
    {
        if (!folder.Paths.Contains(path, StringComparer.Ordinal)) throw new ArgumentException("Choose a listed project file.", nameof(path));
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is not (".md" or ".txt" or ".cs" or ".js" or ".ts" or ".tsx" or ".jsx" or ".py" or ".java" or ".rs" or ".go" or ".cpp" or ".h" or ".html" or ".css" or ".csproj" or ".slnx"))
            return "Preview supports Markdown, text and source files.";
        var (text, truncated) = ReadText(folder.Root, path);
        return truncated ? text + "\n[Preview limited to 32K characters]" : text;
    }

    private static (string Text, bool Truncated) ReadText(string root, string path)
    {
        var absolute = Path.GetFullPath(Path.Combine(root, path));
        var relative = Path.GetRelativePath(root, absolute);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative))
            throw new InvalidDataException("File outside the workspace.");
        var current = root;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked files are excluded.");
        }
        using var reader = File.OpenText(absolute);
        var buffer = new char[32768];
        var count = reader.ReadBlock(buffer, 0, buffer.Length);
        return (new string(buffer, 0, count), reader.Peek() >= 0);
    }

    private static int Priority(string name) => name.ToUpperInvariant() switch
    {
        "HANDOFF" or "PROGRESS" or "TASKS" => 0,
        "README" or "PROJECT" or "REQUIREMENTS" or "ROADMAP" => 1,
        _ => 2
    };

    private static bool Starts(string value, params string[] terms) =>
        terms.Any(term => value.StartsWith(term, StringComparison.OrdinalIgnoreCase));

    private static string Shorten(string value) => value.Length <= 280 ? value : value[..277] + "...";

    private static void Add(List<FolderInsight> items, string value, string source)
    {
        var shortText = Shorten(value);
        if (items.Count < 40 && shortText.Length > 0 && !items.Any(i => i.Text == shortText)) items.Add(new(shortText, source));
    }
}
