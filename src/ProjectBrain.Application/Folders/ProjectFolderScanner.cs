using System.Text.Json;
using System.Text.RegularExpressions;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Folders;

public sealed record FolderInsight(string Text, string Source, string? Section = null);

public sealed record SchemaModelSummary(string Name, string Source, string[] Fields);

public sealed record CodeModuleSummary(
    string Name,
    string RootPath,
    int FileCount,
    string[] SampleFiles,
    string[] KeySymbols);

public sealed record FolderAnalysis(string Root, string Phase, string[] Paths,
    FolderInsight[] Requirements, FolderInsight[] NextSteps, string[] Warnings)
{
    public string Summary =>
        $"Folder scan · {Paths.Length:N0} files · {DocumentExcerpts.Count} docs · {CompletedItems.Count} done · {CurrentItems.Count} active · {NextSteps.Length} next steps" +
        (Git.IsGitRepository ? $" · git:{Git.Branch}" : string.Empty);

    public IReadOnlyList<FolderInsight> DocumentExcerpts { get; init; } = [];
    public IReadOnlyList<FolderInsight> CompletedItems { get; init; } = [];
    public IReadOnlyList<FolderInsight> CurrentItems { get; init; } = [];
    public IReadOnlyList<FolderInsight> BlockedItems { get; init; } = [];
    public IReadOnlyList<FolderInsight> Decisions { get; init; } = [];
    public IReadOnlyList<FolderInsight> CodeTodos { get; init; } = [];
    public IReadOnlyList<FolderInsight> CodeStubs { get; init; } = [];
    public IReadOnlyList<CodeModuleSummary> Modules { get; init; } = [];
    public IReadOnlyList<string> TechStack { get; init; } = [];
    public string? DetectedPurpose { get; init; }
    public string? SetupHint { get; init; }
    public ProjectDevelopmentPhase InferredPhase { get; init; } = ProjectDevelopmentPhase.Unknown;
    public string InferredPhaseReason { get; init; } = string.Empty;
    public GitWorkspaceSnapshot Git { get; init; } = GitWorkspaceSnapshot.None;
    public IReadOnlyList<string> DataEntities { get; init; } = [];
    public IReadOnlyList<SchemaModelSummary> SchemaModels { get; init; } = [];
    public IReadOnlyList<string> ApiEndpoints { get; init; } = [];
    public IReadOnlyList<string> UiScreens { get; init; } = [];
    public IReadOnlyList<string> EntryPoints { get; init; } = [];
    public IReadOnlyList<string> CodeGaps { get; init; } = [];
    public IReadOnlyList<string> RunScripts { get; init; } = [];
    public DocumentationHealthReport DocumentationHealth { get; init; } = DocumentationHealthReport.Empty;
}

public static partial class ProjectFolderScanner
{
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "bin", "obj", "dist", "build", "vendor", "target", "__pycache__", "venv", ".venv", "packages", ".git", ".vs", ".next", "out", "coverage"
    };

    private static readonly HashSet<string> IgnoredMarkdownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "LICENSE", "LICENSES", "NOTICE", "CHANGELOG", "HISTORY", "CODE_OF_CONDUCT", "CONTRIBUTING", "AUTHORS", "THIRD_PARTY_NOTICES"
    };

    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".java", ".go", ".rs", ".cpp", ".h", ".sql", ".vue", ".svelte", ".dart", ".kt", ".swift", ".php", ".rb"
    };

    [GeneratedRegex(@"(?://|#|/\*|--)\s*(TODO|FIXME|BUG|HACK)\b[:\s-]*(.+)", RegexOptions.IgnoreCase)]
    private static partial Regex CodeTodoRegex();

    [GeneratedRegex(@"^[-*+]\s*\[(?<mark>[xX ~/\-])\]\s*(?<text>.+)$")]
    private static partial Regex CheckboxRegex();

    [GeneratedRegex(@"\b(?:class|interface|record|enum|struct|def|function|export\s+default\s+function|export\s+function|export\s+const)\s+(?<name>[A-Za-z_][A-Za-z0-9_]{2,48})\b")]
    private static partial Regex CodeSymbolRegex();

    [GeneratedRegex(@"\b(NotImplementedException|NotImplementedError|unimplemented!\(|todo!\(|throw\s+new\s+Error\([""']not\s+implemented)", RegexOptions.IgnoreCase)]
    private static partial Regex CodeStubRegex();

    [GeneratedRegex(@"^\s*model\s+(?<name>[A-Z][A-Za-z0-9_]{1,48})\s*\{", RegexOptions.Multiline)]
    private static partial Regex PrismaModelRegex();

    [GeneratedRegex(@"\bDbSet<\s*(?<name>[A-Z][A-Za-z0-9_]{1,48})\s*>", RegexOptions.None)]
    private static partial Regex EfDbSetRegex();

    [GeneratedRegex(@"\bCREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?[`""\[]?(?<name>[A-Za-z_][A-Za-z0-9_]{1,48})[`""\]]?", RegexOptions.IgnoreCase)]
    private static partial Regex SqlTableRegex();

    [GeneratedRegex(@"(?:\[Http(?<verb>Get|Post|Put|Patch|Delete)\s*\(\s*""(?<route>[^""]*)""\s*\)\]|Map(?<mverb>Get|Post|Put|Patch|Delete)\s*\(\s*""(?<mroute>[^""]+)""|(?:router|app)\.(?<everb>get|post|put|patch|delete)\s*\(\s*['""](?<eroute>[^'""]+)['""])", RegexOptions.IgnoreCase)]
    private static partial Regex ApiRouteRegex();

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
            .Where(p => !IsIgnoredMarkdown(p))
            .OrderBy(p => Priority(Path.GetFileNameWithoutExtension(p))).ThenBy(p => p.Length).ToArray();

        var excerpts = new List<FolderInsight>();
        var auditedDocs = new List<AuditedDocumentInfo>();
        var requirements = new List<FolderInsight>();
        var next = new List<FolderInsight>();
        var completed = new List<FolderInsight>();
        var current = new List<FolderInsight>();
        var blocked = new List<FolderInsight>();
        var decisions = new List<FolderInsight>();
        var codeTodos = new List<FolderInsight>();
        var codeStubs = new List<FolderInsight>();
        string? phase = null;
        string? readmePurpose = null;

        foreach (var path in docs.Take(64))
        {
            try
            {
                var (document, truncated) = ReadText(root, path);
                if (truncated) warnings.Add($"Read only the first 32K characters of {path}.");
                auditedDocs.Add(DocumentationHealthAuditor.InspectDocument(path, document));
                if (document.Trim().Length > 0) excerpts.Add(new(document[..Math.Min(2000, document.Length)].Trim(), path));

                if (readmePurpose is null && Path.GetFileNameWithoutExtension(path).Equals("README", StringComparison.OrdinalIgnoreCase))
                    readmePurpose = ExtractIntroParagraph(document);

                var isDecisionDoc = path.Contains("decision", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("adr", StringComparison.OrdinalIgnoreCase);
                var isRiskDoc = path.Contains("risk", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("blocker", StringComparison.OrdinalIgnoreCase);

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

                    if (line.StartsWith('#'))
                    {
                        heading = line.TrimStart('#', ' ').Trim();
                        continue;
                    }

                    if (line.StartsWith('|') && line.EndsWith('|') && !line.Contains("---", StringComparison.Ordinal))
                    {
                        ParseMarkdownTableRow(line, source, heading, completed, current, blocked, next);
                        continue;
                    }

                    var checkbox = CheckboxRegex().Match(line);
                    if (checkbox.Success)
                    {
                        var mark = checkbox.Groups["mark"].Value;
                        var itemText = checkbox.Groups["text"].Value.Trim();
                        if (mark.Equals("x", StringComparison.OrdinalIgnoreCase))
                            Add(completed, itemText, source, heading);
                        else if (mark is "~" or "/")
                            Add(current, itemText, source, heading);
                        else
                            Add(next, itemText, source, heading);
                        continue;
                    }

                    var content = line.TrimStart('#', '-', '*', ' ').Trim();
                    if (content.Length == 0) continue;

                    if (phase == null && (Starts(content, "phase:", "current phase:", "stage:", "المرحلة:", "aşama:") ||
                        Starts(heading, "current phase", "current stage", "المرحلة الحالية", "mevcut aşama")))
                    {
                        phase = $"{Shorten(content)} ({source})";
                        continue;
                    }

                    if (content.StartsWith("[x]", StringComparison.OrdinalIgnoreCase))
                    {
                        Add(completed, content[3..].Trim(), source, heading);
                        continue;
                    }
                    if (content.StartsWith("[~]", StringComparison.Ordinal) || content.StartsWith("[/]", StringComparison.Ordinal))
                    {
                        Add(current, content[3..].Trim(), source, heading);
                        continue;
                    }
                    if (content.StartsWith("[ ]", StringComparison.Ordinal))
                    {
                        Add(next, content[3..].Trim(), source, heading);
                        continue;
                    }

                    if (isDecisionDoc && IsListOrNumberedItem(line))
                    {
                        Add(decisions, StripNumberPrefix(content), source, heading);
                        continue;
                    }

                    if (isRiskDoc && IsListOrNumberedItem(line))
                    {
                        Add(blocked, StripNumberPrefix(content), source, heading);
                        continue;
                    }

                    if (Starts(content, "done:", "completed:", "finished:", "مكتمل:", "تم:") ||
                        Starts(heading, "completed", "done", "finished", "implemented", "المكتمل", "tamamlanan"))
                    {
                        if (IsListOrNumberedItem(line) || Starts(content, "done:", "completed:", "finished:"))
                            Add(completed, StripNumberPrefix(content), source, heading);
                    }
                    else if (Starts(content, "in progress:", "active:", "wip:", "current:", "قيد التنفيذ:") ||
                        Starts(heading, "active", "in progress", "current", "working on", "wip", "الحالي", "قيد التنفيذ", "aktif"))
                    {
                        if (IsListOrNumberedItem(line) || Starts(content, "in progress:", "active:", "wip:", "current:"))
                            Add(current, StripNumberPrefix(content), source, heading);
                    }
                    else if (Starts(content, "blocked:", "blocker:", "risk:", "عائق:", "engel:") ||
                        Starts(heading, "blocked", "blocker", "known risk", "risk", "limitation", "العوائق", "engeller"))
                    {
                        if (IsListOrNumberedItem(line) || Starts(content, "blocked:", "blocker:", "risk:"))
                            Add(blocked, StripNumberPrefix(content), source, heading);
                    }
                    else if (Starts(content, "decision:", "adr:") ||
                        Starts(heading, "decision", "architecture decision", "القرارات", "kararlar"))
                    {
                        if (IsListOrNumberedItem(line) || Starts(content, "decision:", "adr:"))
                            Add(decisions, StripNumberPrefix(content), source, heading);
                    }
                    else if (Starts(content, "next:", "todo:", "التالي:", "sonraki:") ||
                        Starts(heading, "next", "todo", "upcoming", "pending", "remaining", "backlog", "roadmap", "الخطو", "sonraki"))
                    {
                        Add(next, StripNumberPrefix(content), source, heading);
                    }
                    else if (Starts(heading, "requirement", "scope", "feature", "متطلبات", "المتطلبات", "gereksinim") ||
                        Starts(content, "requirement:", "must ", "يجب"))
                    {
                        Add(requirements, StripNumberPrefix(content), source, heading);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                warnings.Add($"Could not read {path}.");
            }
        }

        // Scan bounded source files for TODO / FIXME / BUG comments, stubs, and code symbols
        var symbolsByPath = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var sourceFiles = paths.Where(p => SourceExtensions.Contains(Path.GetExtension(p)))
            .Where(p => !p.Contains(".Designer.", StringComparison.OrdinalIgnoreCase) && !p.Contains("ModelSnapshot", StringComparison.OrdinalIgnoreCase))
            .Take(90)
            .ToArray();

        foreach (var srcPath in sourceFiles)
        {
            try
            {
                var (sourceText, _) = ReadText(root, srcPath);
                var lines = sourceText.Split('\n');
                var fileSymbols = new List<string>();
                for (var i = 0; i < lines.Length; i++)
                {
                    var lineText = lines[i];
                    if (fileSymbols.Count < 6)
                    {
                        var symMatch = CodeSymbolRegex().Match(lineText);
                        if (symMatch.Success)
                        {
                            var sym = symMatch.Groups["name"].Value;
                            if (!fileSymbols.Contains(sym, StringComparer.Ordinal))
                                fileSymbols.Add(sym);
                        }
                    }

                    if (codeTodos.Count < 30)
                    {
                        var todoMatch = CodeTodoRegex().Match(lineText);
                        if (todoMatch.Success)
                        {
                            var tag = todoMatch.Groups[1].Value.ToUpperInvariant();
                            var detail = todoMatch.Groups[2].Value.Trim().TrimEnd('*', '/').Trim();
                            if (detail.Length >= 4)
                            {
                                var insight = $"{tag}: {detail}";
                                var location = $"{srcPath}:{i + 1}";
                                Add(codeTodos, insight, location);
                                if (tag is "FIXME" or "BUG")
                                    Add(blocked, insight, location);
                            }
                        }
                    }

                    if (codeStubs.Count < 20 && CodeStubRegex().IsMatch(lineText))
                    {
                        var location = $"{srcPath}:{i + 1}";
                        Add(codeStubs, $"Unimplemented stub in {Path.GetFileName(srcPath)} (line {i + 1})", location);
                    }
                }
                if (fileSymbols.Count > 0) symbolsByPath[srcPath] = fileSymbols;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Ignore unreadable individual source files during code scan.
            }
        }

        var git = GitWorkspaceInspector.Inspect(root);
        var (techStack, manifestPurpose, setupHint) = DetectTechStackAndManifests(root, paths);
        var modules = BuildCodeModules(paths, symbolsByPath);
        var (dataEntities, schemaModels, apiEndpoints, uiScreens, entryPoints, runScripts) = ExtractArchitecturalSignals(root, paths);
        var (inferredPhase, inferredPhaseReason) = InferDevelopmentPhase(phase, paths, docs, completed, current, next, git);

        var repoName = new DirectoryInfo(root).Name;
        var detectedPurpose = !string.IsNullOrWhiteSpace(readmePurpose)
            ? readmePurpose
            : !string.IsNullOrWhiteSpace(manifestPurpose)
                ? manifestPurpose
                : BuildInferredPurpose(repoName, techStack, modules, paths.Count);

        var docHealth = DocumentationHealthAuditor.Audit(
            repoName,
            auditedDocs,
            techStack,
            modules,
            dataEntities,
            apiEndpoints,
            entryPoints,
            completed.Count + current.Count + next.Count + blocked.Count);

        var codeGaps = BuildCodeGaps(paths, schemaModels, apiEndpoints, uiScreens, codeStubs, git);

        if (docs.Length > 64) warnings.Add("Read the first 64 prioritized Markdown documents.");
        if (docs.Length == 0) warnings.Add("No Markdown documents found; analyzed source code structure instead.");
        if (docHealth.NeedsAttention && !string.IsNullOrWhiteSpace(docHealth.SummaryWarning))
            warnings.Add(docHealth.SummaryWarning);
        // Preserve the original titles so sync can deduplicate against CodeTodos and CodeStubs.
        foreach (var item in codeStubs.Concat(codeTodos))
        {
            if (item.Text.StartsWith("FIXME:", StringComparison.Ordinal) ||
                item.Text.StartsWith("BUG:", StringComparison.Ordinal)) continue;
            Add(next, item.Text, item.Source);
        }

        // A symbol is evidence of code to inspect, not proof of implementation or missing functionality.
        if (next.Count == 0 && current.Count == 0 && blocked.Count == 0 && sourceFiles.Length > 0)
        {
            var candidate = sourceFiles
                .OrderByDescending(path => git.ModifiedFiles.Contains(path, StringComparer.OrdinalIgnoreCase))
                .ThenByDescending(path => entryPoints.Contains(path, StringComparer.OrdinalIgnoreCase))
                .ThenByDescending(symbolsByPath.ContainsKey)
                .ThenBy(path => path, StringComparer.Ordinal)
                .First();
            var target = symbolsByPath.TryGetValue(candidate, out var symbols)
                ? $"{symbols[0]} in {candidate}" : candidate;
            Add(next, $"Verify the behavior of {target} against existing tests and record any uncovered cases.", candidate);
        }
        if (next.Count == 0 && docs.Length > 0)
            next.Add(new($"Review {docs[0]} and record the next implementation task.", docs[0]));

        return new(root, phase ?? $"{inferredPhase} (inferred)", paths.ToArray(), requirements.ToArray(), next.ToArray(), warnings.ToArray())
        {
            DocumentExcerpts = excerpts,
            CompletedItems = completed,
            CurrentItems = current,
            BlockedItems = blocked,
            Decisions = decisions,
            CodeTodos = codeTodos,
            CodeStubs = codeStubs,
            Modules = modules,
            TechStack = techStack,
            DetectedPurpose = detectedPurpose,
            SetupHint = setupHint,
            InferredPhase = inferredPhase,
            InferredPhaseReason = inferredPhaseReason,
            Git = git,
            DataEntities = dataEntities,
            SchemaModels = schemaModels,
            ApiEndpoints = apiEndpoints,
            UiScreens = uiScreens,
            EntryPoints = entryPoints,
            CodeGaps = codeGaps,
            RunScripts = runScripts,
            DocumentationHealth = docHealth
        };
    }

    private static (string[] Entities, SchemaModelSummary[] SchemaModels, string[] Endpoints, string[] UiScreens, string[] EntryPoints, string[] RunScripts)
        ExtractArchitecturalSignals(string root, List<string> paths)
    {
        var entities = new List<string>();
        var schemaModels = new List<SchemaModelSummary>();
        var endpoints = new List<string>();
        var uiScreens = new List<string>();
        var entryPoints = new List<string>();
        var runScripts = new List<string>();

        void AddUnique(List<string> target, string value, int cap)
        {
            var trimmed = value.Trim();
            if (trimmed.Length < 2 || target.Count >= cap) return;
            if (!target.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
                target.Add(trimmed);
        }

        // 1. Entry points, Next.js UI Screens, WinForms Forms, and Next.js App Router API routes
        foreach (var path in paths)
        {
            var file = Path.GetFileName(path);
            if (file.Equals("Program.cs", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("MainForm.cs", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("App.tsx", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("main.ts", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("main.py", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("manage.py", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase) ||
                file.Equals("docker-compose.yml", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("app/layout.tsx", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("app/page.tsx", StringComparison.OrdinalIgnoreCase))
            {
                AddUnique(entryPoints, path, 10);
            }

            // Next.js App Router API routes
            var apiIdx = path.IndexOf("app/api/", StringComparison.OrdinalIgnoreCase);
            if (apiIdx >= 0 && (file.Equals("route.ts", StringComparison.OrdinalIgnoreCase) || file.Equals("route.js", StringComparison.OrdinalIgnoreCase)))
            {
                var routePath = "/" + path[(apiIdx + 4)..].Replace("/route.ts", "", StringComparison.OrdinalIgnoreCase)
                    .Replace("/route.js", "", StringComparison.OrdinalIgnoreCase);
                AddUnique(endpoints, routePath, 24);
            }

            // Next.js App Router UI pages (app/**/page.tsx)
            var appIdx = path.IndexOf("app/", StringComparison.OrdinalIgnoreCase);
            if (appIdx >= 0 && (file.Equals("page.tsx", StringComparison.OrdinalIgnoreCase) || file.Equals("page.jsx", StringComparison.OrdinalIgnoreCase)))
            {
                var rel = path[(appIdx + 4)..];
                var segments = rel.Split('/', StringSplitOptions.RemoveEmptyEntries)
                    .Where(s => !s.Equals("page.tsx", StringComparison.OrdinalIgnoreCase) &&
                                !s.Equals("page.jsx", StringComparison.OrdinalIgnoreCase) &&
                                !(s.StartsWith('(') && s.EndsWith(')')))
                    .ToArray();
                var screenRoute = "/" + string.Join('/', segments);
                AddUnique(uiScreens, screenRoute, 24);
            }
            else if ((file.EndsWith("Form.cs", StringComparison.OrdinalIgnoreCase) ||
                      file.EndsWith("Dialog.cs", StringComparison.OrdinalIgnoreCase)) &&
                     !file.Contains(".Designer.", StringComparison.OrdinalIgnoreCase))
            {
                AddUnique(uiScreens, Path.GetFileNameWithoutExtension(file), 20);
            }
        }

        // 2. Prisma schemas (with fields!), EF DbContext files, SQL migrations
        var schemaFiles = paths.Where(p =>
            p.EndsWith("schema.prisma", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("DbContext", StringComparison.OrdinalIgnoreCase) ||
            p.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .Take(12)
            .ToArray();

        foreach (var sf in schemaFiles)
        {
            try
            {
                var (text, _) = ReadText(root, sf);
                if (sf.EndsWith("schema.prisma", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (Match m in PrismaModelRegex().Matches(text))
                    {
                        var name = m.Groups["name"].Value;
                        AddUnique(entities, name, 28);
                        if (schemaModels.Count < 20 && !schemaModels.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                        {
                            var fields = ExtractBraceBlockFields(text, m.Index + m.Length, isSql: false);
                            schemaModels.Add(new SchemaModelSummary(name, sf, fields));
                        }
                    }
                }
                else if (sf.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (Match m in EfDbSetRegex().Matches(text))
                    {
                        var name = m.Groups["name"].Value;
                        AddUnique(entities, name, 28);
                        if (schemaModels.Count < 20 && !schemaModels.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                            schemaModels.Add(new SchemaModelSummary(name, sf, []));
                    }
                }
                else if (sf.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (Match m in SqlTableRegex().Matches(text))
                    {
                        var name = m.Groups["name"].Value;
                        AddUnique(entities, name, 28);
                        if (schemaModels.Count < 20 && !schemaModels.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                            schemaModels.Add(new SchemaModelSummary(name, sf, []));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Ignore unreadable individual schema files.
            }
        }

        // 3. ASP.NET / Express / FastAPI route files
        var routeFiles = paths.Where(p =>
            (p.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
             p.Contains("Router", StringComparison.OrdinalIgnoreCase) ||
             p.Contains("Routes", StringComparison.OrdinalIgnoreCase) ||
             p.Contains("Endpoints", StringComparison.OrdinalIgnoreCase)) &&
            SourceExtensions.Contains(Path.GetExtension(p)))
            .Take(16)
            .ToArray();

        foreach (var rf in routeFiles)
        {
            try
            {
                var (text, _) = ReadText(root, rf);
                foreach (Match m in ApiRouteRegex().Matches(text))
                {
                    var verb = (m.Groups["verb"].Value + m.Groups["mverb"].Value + m.Groups["everb"].Value).ToUpperInvariant();
                    var route = m.Groups["route"].Value + m.Groups["mroute"].Value + m.Groups["eroute"].Value;
                    if (!string.IsNullOrWhiteSpace(route))
                        AddUnique(endpoints, $"{verb} {route}", 24);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Ignore unreadable route files.
            }
        }

        // 4. Real runnable scripts from package.json
        var pkgJson = paths.FirstOrDefault(p => p.Equals("package.json", StringComparison.OrdinalIgnoreCase));
        if (pkgJson is not null)
        {
            try
            {
                var (pkgText, _) = ReadText(root, pkgJson);
                using var doc = JsonDocument.Parse(pkgText);
                if (doc.RootElement.TryGetProperty("scripts", out var scripts) && scripts.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in scripts.EnumerateObject().Take(10))
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String)
                            AddUnique(runScripts, $"npm run {prop.Name}  ({Shorten(prop.Value.GetString() ?? "")})", 10);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
            {
                // Ignore malformed package.json
            }
        }

        return (entities.ToArray(), schemaModels.ToArray(), endpoints.ToArray(), uiScreens.ToArray(), entryPoints.ToArray(), runScripts.ToArray());
    }

    private static string[] ExtractBraceBlockFields(string text, int startAfterOpenBrace, bool isSql)
    {
        var close = text.IndexOf(isSql ? ')' : '}', startAfterOpenBrace);
        if (close <= startAfterOpenBrace) return [];
        var body = text[startAfterOpenBrace..Math.Min(close, startAfterOpenBrace + 1800)];
        var fields = new List<string>();
        foreach (var raw in body.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("@@", StringComparison.Ordinal))
                continue;
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && char.IsLetter(parts[0][0]))
            {
                var fieldSpec = $"{parts[0]}: {parts[1].TrimEnd(',')}";
                if (!fields.Contains(fieldSpec, StringComparer.OrdinalIgnoreCase))
                    fields.Add(fieldSpec);
                if (fields.Count >= 8) break;
            }
        }
        return fields.ToArray();
    }

    private static string[] BuildCodeGaps(
        List<string> paths,
        SchemaModelSummary[] schemaModels,
        string[] apiEndpoints,
        string[] uiScreens,
        List<FolderInsight> codeStubs,
        GitWorkspaceSnapshot git)
    {
        var gaps = new List<string>();
        var testFiles = paths.Where(p => p.Contains("test", StringComparison.OrdinalIgnoreCase) || p.Contains("spec", StringComparison.OrdinalIgnoreCase)).ToArray();

        if (apiEndpoints.Length >= 3 && testFiles.Length == 0)
            gaps.Add($"Found {apiEndpoints.Length} API endpoint(s) with 0 automated test files — add API integration tests.");
        else if (uiScreens.Length >= 3 && testFiles.Length == 0)
            gaps.Add($"Found {uiScreens.Length} UI screen(s) with 0 automated test files — add core workflow tests.");

        if (schemaModels.Length > 0 && apiEndpoints.Length > 0)
        {
            var unexposed = new List<string>();
            foreach (var model in schemaModels.Take(16))
            {
                var stem = model.Name.TrimEnd('s', 'S');
                if (stem.Length < 3) continue;
                var hasEndpointOrService = apiEndpoints.Any(e => e.Contains(stem, StringComparison.OrdinalIgnoreCase)) ||
                    paths.Any(p => p.Contains(stem, StringComparison.OrdinalIgnoreCase) && !p.Contains("prisma", StringComparison.OrdinalIgnoreCase) && !p.Contains("migration", StringComparison.OrdinalIgnoreCase));
                if (!hasEndpointOrService) unexposed.Add(model.Name);
            }
            if (unexposed.Count > 0)
                gaps.Add($"Schema model(s) with no matching API route or service file yet: {string.Join(", ", unexposed.Take(6))}.");
        }

        if (codeStubs.Count > 0)
            gaps.Add($"{codeStubs.Count} unimplemented code stub(s) detected (e.g. {codeStubs[0].Source}).");

        if (git.IsGitRepository && git.PendingChangeCount >= 10)
            gaps.Add($"{git.PendingChangeCount} uncommitted file(s) on branch '{git.Branch}' — consider committing or splitting work.");

        return gaps.ToArray();
    }

    private static List<CodeModuleSummary> BuildCodeModules(
        List<string> paths,
        Dictionary<string, List<string>> symbolsByPath)
    {
        var sourcePaths = paths.Where(p => SourceExtensions.Contains(Path.GetExtension(p)) ||
            p.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
            p.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
            p.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (sourcePaths.Length == 0) return [];

        string ModuleKey(string relativePath)
        {
            var parts = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 1) return "Core / Root";
            if ((parts[0].Equals("src", StringComparison.OrdinalIgnoreCase) ||
                 parts[0].Equals("app", StringComparison.OrdinalIgnoreCase) ||
                 parts[0].Equals("lib", StringComparison.OrdinalIgnoreCase)) && parts.Length >= 3)
            {
                return $"{parts[0]}/{parts[1]}";
            }
            return parts[0];
        }

        return sourcePaths
            .GroupBy(ModuleKey, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Take(8)
            .Select(group =>
            {
                var files = group.ToArray();
                var symbols = files
                    .Where(symbolsByPath.ContainsKey)
                    .SelectMany(f => symbolsByPath[f])
                    .Distinct(StringComparer.Ordinal)
                    .Take(8)
                    .ToArray();
                var displayName = FormatModuleName(group.Key);
                return new CodeModuleSummary(displayName, group.Key, files.Length, files.Take(5).ToArray(), symbols);
            })
            .ToList();
    }

    private static string FormatModuleName(string key)
    {
        if (key == "Core / Root") return key;
        var leaf = key.Contains('/', StringComparison.Ordinal) ? key[(key.LastIndexOf('/') + 1)..] : key;
        return leaf.Replace('-', ' ').Replace('_', ' ').Trim();
    }

    private static string? ExtractIntroParagraph(string markdown)
    {
        var lines = markdown.Split('\n');
        var paragraph = new List<string>();
        var inFence = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.StartsWith("```", StringComparison.Ordinal)) { inFence = !inFence; continue; }
            if (inFence) continue;
            if (line.Length == 0)
            {
                if (paragraph.Count > 0) break;
                continue;
            }
            if (line.StartsWith('#') || line.StartsWith("![", StringComparison.Ordinal) || line.StartsWith("[![", StringComparison.Ordinal) || line.StartsWith('|') || line.StartsWith('>'))
                continue;
            if (line.StartsWith('-') || line.StartsWith('*'))
            {
                if (paragraph.Count > 0) break;
                continue;
            }
            paragraph.Add(line.Replace("**", string.Empty, StringComparison.Ordinal));
            if (paragraph.Count >= 3) break;
        }
        if (paragraph.Count == 0) return null;
        var joined = string.Join(" ", paragraph).Trim();
        return joined.Length >= 18 ? Shorten(joined) : null;
    }

    private static string? BuildInferredPurpose(string folderName, List<string> techStack, List<CodeModuleSummary> modules, int fileCount)
    {
        if (fileCount == 0) return null;
        var stackText = techStack.Count > 0 ? string.Join(", ", techStack.Take(4)) : "software";
        var moduleNames = modules.Where(m => !m.Name.Contains("test", StringComparison.OrdinalIgnoreCase))
            .Take(4)
            .Select(m => m.Name)
            .ToArray();
        var modulePart = moduleNames.Length > 0
            ? $" organized around {string.Join(", ", moduleNames)}"
            : string.Empty;
        return $"{folderName} is a {stackText} project ({fileCount:N0} files){modulePart}.";
    }

    private static void ParseMarkdownTableRow(
        string line,
        string source,
        string heading,
        List<FolderInsight> completed,
        List<FolderInsight> current,
        List<FolderInsight> blocked,
        List<FolderInsight> next)
    {
        var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
        if (cells.Length < 2) return;
        if (cells[0].Equals("Milestone", StringComparison.OrdinalIgnoreCase) ||
            cells[0].Equals("Task", StringComparison.OrdinalIgnoreCase) ||
            cells[0].Equals("Item", StringComparison.OrdinalIgnoreCase) ||
            cells[0].Equals("Feature", StringComparison.OrdinalIgnoreCase))
            return;

        var statusCell = cells[^1];
        var label = cells.Length >= 3 ? $"{cells[0]} — {cells[1]}" : cells[0];
        if (label.Length < 3) return;

        if (ContainsAny(statusCell, "complete", "done", "implemented", "passed", "verified", "shipped", "tamamland"))
            Add(completed, label, source, heading);
        else if (ContainsAny(statusCell, "in progress", "active", "wip", "working", "devam"))
            Add(current, label, source, heading);
        else if (ContainsAny(statusCell, "blocked", "blocker", "failed", "engel"))
            Add(blocked, label, source, heading);
        else if (ContainsAny(statusCell, "pending", "planned", "todo", "not started", "backlog", "bekliyor"))
            Add(next, label, source, heading);
    }

    private static (List<string> Stack, string? ManifestPurpose, string? SetupHint) DetectTechStackAndManifests(string root, List<string> paths)
    {
        var stack = new List<string>();
        var setupSteps = new List<string>();
        string? manifestPurpose = null;

        void Tag(string name) { if (!stack.Contains(name, StringComparer.OrdinalIgnoreCase)) stack.Add(name); }
        void Step(string cmd) { if (!setupSteps.Contains(cmd, StringComparer.Ordinal)) setupSteps.Add(cmd); }

        var hasDotnet = paths.Any(p => p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
        var hasPackageJson = paths.Any(p => p.EndsWith("package.json", StringComparison.OrdinalIgnoreCase));
        var hasPython = paths.Any(p => p.EndsWith(".py", StringComparison.OrdinalIgnoreCase));
        var hasHtml = paths.Any(p => p.EndsWith(".html", StringComparison.OrdinalIgnoreCase));

        if (hasDotnet)
        {
            Tag("C# / .NET");
            var sln = paths.FirstOrDefault(p => p.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".sln", StringComparison.OrdinalIgnoreCase));
            Step(sln is not null ? $"dotnet restore {sln} && dotnet build {sln}" : "dotnet restore && dotnet build");
        }
        if (paths.Any(p => p.EndsWith(".ts", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase)))
            Tag("TypeScript");
        else if (paths.Any(p => p.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".jsx", StringComparison.OrdinalIgnoreCase)))
            Tag("JavaScript");
        if (hasHtml && !hasPackageJson) Tag("HTML / CSS");
        if (hasPython)
        {
            Tag("Python");
            if (paths.Any(p => p.EndsWith("requirements.txt", StringComparison.OrdinalIgnoreCase)))
                Step("pip install -r requirements.txt");
        }
        if (paths.Any(p => p.EndsWith(".java", StringComparison.OrdinalIgnoreCase))) Tag("Java");
        if (paths.Any(p => p.EndsWith(".go", StringComparison.OrdinalIgnoreCase))) Tag("Go");
        if (paths.Any(p => p.EndsWith(".rs", StringComparison.OrdinalIgnoreCase))) Tag("Rust");
        if (paths.Any(p => p.EndsWith(".dart", StringComparison.OrdinalIgnoreCase))) Tag("Flutter / Dart");
        if (paths.Any(p => p.EndsWith("Dockerfile", StringComparison.OrdinalIgnoreCase) || p.EndsWith("docker-compose.yml", StringComparison.OrdinalIgnoreCase)))
            Tag("Docker");
        if (hasDotnet && paths.Any(p => p.Contains("Migrations/", StringComparison.OrdinalIgnoreCase)))
            Tag("EF Core Migrations");
        else if (paths.Any(p => p.Contains("prisma/migrations/", StringComparison.OrdinalIgnoreCase)))
            Tag("Prisma Migrations");
        if (paths.Any(p => p.EndsWith("schema.prisma", StringComparison.OrdinalIgnoreCase)))
            Tag("Prisma");
        if (paths.Any(p => p.Contains("Test", StringComparison.OrdinalIgnoreCase) && SourceExtensions.Contains(Path.GetExtension(p))))
            Tag("Automated Tests");

        foreach (var manifest in paths.Where(p => p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || p.EndsWith("package.json", StringComparison.OrdinalIgnoreCase)).Take(8))
        {
            try
            {
                var (text, _) = ReadText(root, manifest);
                if (manifest.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    if (text.Contains("DevExpress", StringComparison.OrdinalIgnoreCase)) Tag("DevExpress WinForms");
                    else if (text.Contains("UseWindowsForms", StringComparison.OrdinalIgnoreCase)) Tag("WinForms");
                    if (text.Contains("UseWPF", StringComparison.OrdinalIgnoreCase)) Tag("WPF");
                    if (text.Contains("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)) Tag("EF Core");
                    if (text.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)) Tag("SQLite");
                    if (text.Contains("SqlServer", StringComparison.OrdinalIgnoreCase)) Tag("SQL Server");
                    if (text.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)) Tag("PostgreSQL");
                    if (text.Contains("xunit", StringComparison.OrdinalIgnoreCase)) Tag("xUnit");
                    if (text.Contains("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)) Tag("ASP.NET Core");
                }
                else if (manifest.EndsWith("package.json", StringComparison.OrdinalIgnoreCase))
                {
                    Step("npm install");
                    using var doc = JsonDocument.Parse(text);
                    if (manifestPurpose is null &&
                        doc.RootElement.TryGetProperty("description", out var desc) &&
                        desc.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(desc.GetString()))
                    {
                        manifestPurpose = Shorten(desc.GetString()!.Trim());
                    }
                    if (doc.RootElement.TryGetProperty("scripts", out var scripts) && scripts.ValueKind == JsonValueKind.Object)
                    {
                        if (scripts.TryGetProperty("dev", out _)) Step("npm run dev");
                        else if (scripts.TryGetProperty("start", out _)) Step("npm start");
                    }
                    if (text.Contains("\"react\"", StringComparison.OrdinalIgnoreCase)) Tag("React");
                    if (text.Contains("\"next\"", StringComparison.OrdinalIgnoreCase)) Tag("Next.js");
                    if (text.Contains("\"vue\"", StringComparison.OrdinalIgnoreCase)) Tag("Vue");
                    if (text.Contains("\"vite\"", StringComparison.OrdinalIgnoreCase)) Tag("Vite");
                    if (text.Contains("\"express\"", StringComparison.OrdinalIgnoreCase)) Tag("Express");
                    if (text.Contains("\"tailwindcss\"", StringComparison.OrdinalIgnoreCase)) Tag("Tailwind CSS");
                    if (text.Contains("\"prisma\"", StringComparison.OrdinalIgnoreCase)) Tag("Prisma");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
            {
                // Ignore unreadable or non-standard manifest files.
            }
        }

        var setup = setupSteps.Count > 0 ? string.Join(Environment.NewLine, setupSteps.Select(s => $"- `{s}`")) : null;
        return (stack, manifestPurpose, setup);
    }

    private static (ProjectDevelopmentPhase Phase, string Reason) InferDevelopmentPhase(
        string? explicitPhase,
        List<string> paths,
        string[] docs,
        List<FolderInsight> completed,
        List<FolderInsight> current,
        List<FolderInsight> next,
        GitWorkspaceSnapshot git)
    {
        if (!string.IsNullOrWhiteSpace(explicitPhase))
        {
            if (explicitPhase.Contains("test", StringComparison.OrdinalIgnoreCase) || explicitPhase.Contains("qa", StringComparison.OrdinalIgnoreCase))
                return (ProjectDevelopmentPhase.Testing, $"Explicitly documented: {explicitPhase}");
            if (explicitPhase.Contains("implement", StringComparison.OrdinalIgnoreCase) || explicitPhase.Contains("build", StringComparison.OrdinalIgnoreCase) || explicitPhase.Contains("develop", StringComparison.OrdinalIgnoreCase))
                return (ProjectDevelopmentPhase.Implementation, $"Explicitly documented: {explicitPhase}");
            if (explicitPhase.Contains("design", StringComparison.OrdinalIgnoreCase) || explicitPhase.Contains("architect", StringComparison.OrdinalIgnoreCase))
                return (ProjectDevelopmentPhase.Design, $"Explicitly documented: {explicitPhase}");
            if (explicitPhase.Contains("require", StringComparison.OrdinalIgnoreCase) || explicitPhase.Contains("plan", StringComparison.OrdinalIgnoreCase) || explicitPhase.Contains("scope", StringComparison.OrdinalIgnoreCase))
                return (ProjectDevelopmentPhase.Requirements, $"Explicitly documented: {explicitPhase}");
        }

        var sourceCount = paths.Count(p => SourceExtensions.Contains(Path.GetExtension(p)) || p.EndsWith(".html", StringComparison.OrdinalIgnoreCase));
        var testCount = paths.Count(p => p.Contains("test", StringComparison.OrdinalIgnoreCase) && SourceExtensions.Contains(Path.GetExtension(p)));
        var hasDesignDocs = docs.Any(d => d.Contains("design", StringComparison.OrdinalIgnoreCase) || d.Contains("architecture", StringComparison.OrdinalIgnoreCase));

        if (sourceCount == 0)
        {
            if (hasDesignDocs)
                return (ProjectDevelopmentPhase.Design, "Architecture/design documentation present without source code yet.");
            if (docs.Length > 0)
                return (ProjectDevelopmentPhase.Requirements, "Documentation found without implementation source files yet.");
            return (ProjectDevelopmentPhase.Unknown, "Insufficient project artifacts to infer a phase.");
        }

        if (testCount > 0 && completed.Count >= next.Count && current.Count == 0 && git.PendingChangeCount == 0)
            return (ProjectDevelopmentPhase.Testing, $"{testCount} test files present and most tracked milestones are complete.");

        if (testCount > 0 && git.RecentCommits.Take(5).Any(c => c.Subject.Contains("test", StringComparison.OrdinalIgnoreCase) || c.Subject.Contains("fix", StringComparison.OrdinalIgnoreCase)))
            return (ProjectDevelopmentPhase.Testing, $"{sourceCount} source files, {testCount} test files, and recent test/fix commits detected.");

        return (ProjectDevelopmentPhase.Implementation, $"{sourceCount} source files detected ({git.PendingChangeCount} uncommitted changes, {next.Count} remaining items).");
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
        if (extension is not (".md" or ".txt" or ".cs" or ".js" or ".ts" or ".tsx" or ".jsx" or ".py" or ".java" or ".rs" or ".go" or ".cpp" or ".h" or ".html" or ".css" or ".csproj" or ".slnx" or ".json" or ".yml" or ".yaml"))
            return "Preview supports Markdown, text, config, and source files.";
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

    private static bool IsIgnoredMarkdown(string relativePath)
    {
        var name = Path.GetFileNameWithoutExtension(relativePath);
        if (IgnoredMarkdownNames.Contains(name)) return true;
        if (relativePath.Contains("/fonts/", StringComparison.OrdinalIgnoreCase) ||
            relativePath.StartsWith("fonts/", StringComparison.OrdinalIgnoreCase) ||
            relativePath.Contains("license", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private static int Priority(string name) => name.ToUpperInvariant() switch
    {
        "HANDOFF" or "PROGRESS" or "TASKS" or "EXECUTION_PLAN" => 0,
        "README" or "PROJECT" or "REQUIREMENTS" or "ROADMAP" or "DECISION_LOG" or "KNOWN_RISKS" => 1,
        _ => 2
    };

    private static bool Starts(string value, params string[] terms) =>
        terms.Any(term => value.StartsWith(term, StringComparison.OrdinalIgnoreCase));

    private static bool ContainsAny(string value, params string[] terms) =>
        terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static bool IsListOrNumberedItem(string rawTrimmed) =>
        rawTrimmed.StartsWith('-') || rawTrimmed.StartsWith('*') || rawTrimmed.StartsWith('•') ||
        (rawTrimmed.Length >= 3 && char.IsDigit(rawTrimmed[0]) && (rawTrimmed[1] == '.' || rawTrimmed[2] == '.'));

    private static string StripNumberPrefix(string text)
    {
        var dot = text.IndexOf(". ", StringComparison.Ordinal);
        if (dot > 0 && dot <= 3 && text[..dot].All(char.IsDigit))
            return text[(dot + 2)..].Trim();
        return text;
    }

    private static string Shorten(string value) => value.Length <= 280 ? value : value[..277] + "...";

    private static void Add(List<FolderInsight> items, string value, string source, string? section = null)
    {
        var cleaned = value.Replace("**", string.Empty, StringComparison.Ordinal).Trim();
        var shortText = Shorten(cleaned);
        var cleanSection = string.IsNullOrWhiteSpace(section) ? null : section.Replace("**", string.Empty, StringComparison.Ordinal).Trim();
        if (items.Count < 40 && shortText.Length > 0 && !items.Any(i => i.Text.Equals(shortText, StringComparison.OrdinalIgnoreCase)))
            items.Add(new(shortText, source, cleanSection));
    }
}
