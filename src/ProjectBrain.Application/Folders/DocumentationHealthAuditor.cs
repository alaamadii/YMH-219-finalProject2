using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ProjectBrain.Application.Folders;

public enum UnderstandingConfidence
{
    Low = 0,
    Medium = 1,
    High = 2
}

public sealed record DocumentationGap(
    string FilePath,
    string Severity,
    string Issue,
    string Recommendation);

public sealed record DocumentationHealthReport(
    int Score,
    UnderstandingConfidence Confidence,
    bool NeedsAttention,
    string SummaryWarning,
    IReadOnlyList<DocumentationGap> Gaps,
    string DocCompletionPrompt)
{
    public static DocumentationHealthReport Empty { get; } = new(
        0,
        UnderstandingConfidence.Low,
        true,
        "No project folder has been scanned yet.",
        [],
        string.Empty);
}

internal sealed record AuditedDocumentInfo(
    string RelativePath,
    int RawLength,
    int ProseLength,
    bool HasPlaceholders,
    bool HasSetupSection,
    int ChecklistItemCount);

/// <summary>
/// Evaluates whether a repository's Markdown documentation (especially README.md and docs/*)
/// gives Project Brain enough context to understand the project accurately, flags missing or
/// incomplete/stub files, and generates a targeted prompt to complete them.
/// </summary>
public static partial class DocumentationHealthAuditor
{
    [GeneratedRegex(@"\b(TBD|WIP|TODO|FIXME|COMING\s+SOON|PLACEHOLDER|TO\s+BE\s+(WRITTEN|COMPLETED|ADDED|DEFINED))\b", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceholderRegex();

    internal static AuditedDocumentInfo InspectDocument(string relativePath, string content)
    {
        var rawLen = content.Length;
        var proseLen = 0;
        var hasSetup = false;
        var checklistItems = 0;

        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("---", StringComparison.Ordinal))
                continue;
            if (line.StartsWith('#'))
            {
                if (line.Contains("setup", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("install", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("getting started", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("run", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("kurulum", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("تشغيل", StringComparison.OrdinalIgnoreCase))
                {
                    hasSetup = true;
                }
                continue;
            }
            if (line.StartsWith("- [", StringComparison.Ordinal) || line.StartsWith("* [", StringComparison.Ordinal))
                checklistItems++;
            proseLen += line.Length;
        }

        if (!hasSetup && (content.Contains("npm install", StringComparison.OrdinalIgnoreCase) ||
                          content.Contains("dotnet ", StringComparison.OrdinalIgnoreCase) ||
                          content.Contains("pip install", StringComparison.OrdinalIgnoreCase) ||
                          content.Contains("docker compose", StringComparison.OrdinalIgnoreCase)))
        {
            hasSetup = true;
        }

        var hasPlaceholders = PlaceholderRegex().IsMatch(content);
        return new AuditedDocumentInfo(relativePath, rawLen, proseLen, hasPlaceholders, hasSetup, checklistItems);
    }

    internal static DocumentationHealthReport Audit(
        string projectName,
        IReadOnlyList<AuditedDocumentInfo> auditedDocs,
        IReadOnlyList<string> techStack,
        IReadOnlyList<CodeModuleSummary> modules,
        IReadOnlyList<string> dataEntities,
        IReadOnlyList<string> apiEndpoints,
        IReadOnlyList<string> entryPoints,
        int totalTrackedSignals)
    {
        var gaps = new List<DocumentationGap>();
        var score = 0;

        // 1. README.md check (30 pts)
        var readme = auditedDocs.FirstOrDefault(d =>
            Path.GetFileName(d.RelativePath).Equals("README.md", StringComparison.OrdinalIgnoreCase));
        if (readme is null)
        {
            gaps.Add(new DocumentationGap(
                "README.md",
                "Critical",
                "Missing root README.md file.",
                "Create README.md describing what the project does, tech stack, architecture overview, and local setup commands."));
        }
        else
        {
            if (readme.ProseLength >= 140) score += 20;
            else
            {
                score += 6;
                gaps.Add(new DocumentationGap(
                    readme.RelativePath,
                    "Warning",
                    $"README.md is too brief ({readme.ProseLength} chars of content) to explain the project clearly.",
                    "Expand README.md with the project's purpose, key features, and module overview."));
            }

            if (readme.HasSetupSection) score += 10;
            else
            {
                gaps.Add(new DocumentationGap(
                    readme.RelativePath,
                    "Warning",
                    "README.md does not document build or run/setup steps.",
                    "Add a 'Setup / How to Run' section with exact local commands."));
            }
        }

        // 2. Architecture / Design documentation check (25 pts)
        var archDoc = auditedDocs.FirstOrDefault(d =>
            d.RelativePath.Contains("architect", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("design", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("project.md", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("overview", StringComparison.OrdinalIgnoreCase));
        if (archDoc is null)
        {
            gaps.Add(new DocumentationGap(
                "docs/architecture.md",
                "Warning",
                "Missing architecture documentation in docs/.",
                "Add docs/architecture.md explaining layers/modules, database schema/entities, and main data flows."));
        }
        else if (archDoc.ProseLength < 100)
        {
            score += 8;
            gaps.Add(new DocumentationGap(
                archDoc.RelativePath,
                "Warning",
                $"Architecture doc '{archDoc.RelativePath}' is an incomplete stub ({archDoc.ProseLength} chars).",
                $"Complete {archDoc.RelativePath} with concrete module responsibilities and system interactions."));
        }
        else
        {
            score += 25;
        }

        // 3. Task / Progress / Roadmap documentation check (25 pts)
        var taskDoc = auditedDocs.FirstOrDefault(d =>
            d.RelativePath.Contains("task", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("roadmap", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("progress", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("plan", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("handoff", StringComparison.OrdinalIgnoreCase));
        var totalChecklists = auditedDocs.Sum(d => d.ChecklistItemCount);

        if (taskDoc is null && totalChecklists == 0 && totalTrackedSignals < 2)
        {
            gaps.Add(new DocumentationGap(
                "docs/TASKS.md",
                "Warning",
                "No task list, roadmap, or progress file found in docs/.",
                "Add docs/TASKS.md with [x] Completed, [~] In Progress, Blocked, and [ ] Next tasks so Project Brain knows where you stand."));
        }
        else if (taskDoc is not null && taskDoc.ProseLength < 80)
        {
            score += 8;
            gaps.Add(new DocumentationGap(
                taskDoc.RelativePath,
                "Warning",
                $"Task/progress doc '{taskDoc.RelativePath}' is nearly empty ({taskDoc.ProseLength} chars).",
                $"Fill {taskDoc.RelativePath} with current milestones, completed work, blockers, and next steps."));
        }
        else
        {
            score += 25;
        }

        // 4. Technical Decisions / ADR documentation check (10 pts)
        var decisionDoc = auditedDocs.FirstOrDefault(d =>
            d.RelativePath.Contains("decision", StringComparison.OrdinalIgnoreCase) ||
            d.RelativePath.Contains("adr", StringComparison.OrdinalIgnoreCase));
        if (decisionDoc is null)
        {
            gaps.Add(new DocumentationGap(
                "docs/DECISIONS.md",
                "Info",
                "No technical decision log (ADR) found in docs/.",
                "Add docs/DECISIONS.md recording why key frameworks, databases, and patterns were chosen."));
        }
        else if (decisionDoc.ProseLength >= 80)
        {
            score += 10;
        }
        else
        {
            score += 3;
            gaps.Add(new DocumentationGap(
                decisionDoc.RelativePath,
                "Info",
                $"Decision log '{decisionDoc.RelativePath}' is incomplete ({decisionDoc.ProseLength} chars).",
                $"Add context and rationale for major technical choices in {decisionDoc.RelativePath}."));
        }

        // 5. Inspect ALL docs/ Markdown files for stubs or unresolved placeholders (10 pts bonus if clean)
        var docsFolderFiles = auditedDocs
            .Where(d => d.RelativePath.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var stubDocs = new List<AuditedDocumentInfo>();
        foreach (var doc in docsFolderFiles)
        {
            if (doc.ProseLength < 70 || doc.HasPlaceholders)
            {
                stubDocs.Add(doc);
                if (!gaps.Any(g => g.FilePath.Equals(doc.RelativePath, StringComparison.OrdinalIgnoreCase)))
                {
                    var reason = doc.ProseLength < 70
                        ? $"File in docs/ is nearly empty ({doc.ProseLength} chars)."
                        : "File in docs/ contains unfinished placeholders (TODO / TBD / WIP).";
                    gaps.Add(new DocumentationGap(
                        doc.RelativePath,
                        "Warning",
                        reason,
                        $"Complete {doc.RelativePath} with concrete project details so AI analysis has full context."));
                }
            }
        }

        if (docsFolderFiles.Length > 0 && stubDocs.Count == 0)
            score += 10;
        else if (auditedDocs.Count > 0 && stubDocs.Count == 0 && gaps.All(g => g.Severity != "Critical"))
            score += 5;

        score = Math.Clamp(score, 0, 100);

        // Penalty if multiple stub files exist inside docs/
        if (stubDocs.Count >= 2)
            score = Math.Max(15, score - 10);

        var confidence = score >= 75 && gaps.All(g => g.Severity != "Critical")
            ? UnderstandingConfidence.High
            : score >= 45
                ? UnderstandingConfidence.Medium
                : UnderstandingConfidence.Low;

        var needsAttention = confidence != UnderstandingConfidence.High || gaps.Any(g => g.Severity is "Critical" or "Warning");

        var criticalOrWarn = gaps.Where(g => g.Severity is "Critical" or "Warning").ToArray();
        string summaryWarning;
        if (!needsAttention)
        {
            summaryWarning = string.Empty;
        }
        else if (auditedDocs.Count == 0)
        {
            summaryWarning = $"Documentation incomplete ({score}% · {confidence} understanding): No README.md or docs/ files were found. " +
                "Project Brain inferred structure from source code alone — complete README.md, docs/architecture.md, and docs/TASKS.md for high-accuracy AI understanding.";
        }
        else
        {
            var filesList = string.Join(", ", criticalOrWarn.Select(g => g.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Take(4));
            summaryWarning = $"Documentation incomplete ({score}% · {confidence} understanding): Complete these files so Project Brain & AI can understand the project accurately: {filesList}.";
        }

        var prompt = BuildDocCompletionPrompt(projectName, gaps, techStack, modules, dataEntities, apiEndpoints, entryPoints);
        return new DocumentationHealthReport(score, confidence, needsAttention, summaryWarning, gaps, prompt);
    }

    private static string BuildDocCompletionPrompt(
        string projectName,
        IReadOnlyList<DocumentationGap> gaps,
        IReadOnlyList<string> techStack,
        IReadOnlyList<CodeModuleSummary> modules,
        IReadOnlyList<string> dataEntities,
        IReadOnlyList<string> apiEndpoints,
        IReadOnlyList<string> entryPoints)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# Complete Missing / Incomplete Documentation — {projectName}");
        sb.AppendLine();
        sb.AppendLine("Inspect this repository and create or complete the following documentation files accurately based ONLY on the real source code:");
        foreach (var gap in gaps.Take(8))
            sb.AppendLine(CultureInfo.InvariantCulture, $"- **{gap.FilePath}** [{gap.Severity}]: {gap.Issue} -> {gap.Recommendation}");

        sb.AppendLine();
        sb.AppendLine("## Grounded Code Signals Already Detected");
        if (techStack.Count > 0)
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Tech stack: {string.Join(", ", techStack.Take(8))}");
        if (entryPoints.Count > 0)
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Entry points: {string.Join(", ", entryPoints.Take(6))}");
        if (dataEntities.Count > 0)
            sb.AppendLine(CultureInfo.InvariantCulture, $"- Data entities / tables: {string.Join(", ", dataEntities.Take(12))}");
        if (apiEndpoints.Count > 0)
            sb.AppendLine(CultureInfo.InvariantCulture, $"- API endpoints / routes: {string.Join(", ", apiEndpoints.Take(12))}");
        if (modules.Count > 0)
        {
            sb.AppendLine("- Code modules:");
            foreach (var mod in modules.Take(6))
                sb.AppendLine(CultureInfo.InvariantCulture, $"  - {mod.Name} ({mod.RootPath}, {mod.FileCount} files): {string.Join(", ", mod.KeySymbols.Take(5))}");
        }

        sb.AppendLine();
        sb.AppendLine("Rules: Keep each doc concise and factual, use `[x]`/`[~]`/`[ ]` checkboxes in `docs/TASKS.md`, do not invent unimplemented features, and never include secrets or API keys.");
        return sb.ToString().TrimEnd();
    }
}
