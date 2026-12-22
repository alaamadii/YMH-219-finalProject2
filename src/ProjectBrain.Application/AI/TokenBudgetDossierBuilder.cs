using System.Globalization;
using System.Text;
using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Planning;

namespace ProjectBrain.Application.AI;

/// <summary>
/// Compresses an entire software repository scan (potentially thousands of files) into a
/// prioritized, strictly token-budgeted dossier suitable for small local Ollama context windows
/// (e.g., 4,096 tokens) without wasting tokens on boilerplate or losing structural signals.
/// </summary>
public static class TokenBudgetDossierBuilder
{
    public const int DefaultMaxPromptTokens = 2200;

    public static int EstimateTokens(string text) =>
        string.IsNullOrEmpty(text) ? 0 : (text.Length + 3) / 4;

    public static (string Dossier, TokenBudgetStats Stats) Build(
        string projectName,
        FolderAnalysis scan,
        IReadOnlyList<TaskSnapshot> existingTasks,
        IReadOnlyList<MilestoneRecord> existingMilestones,
        int maxPromptTokens = DefaultMaxPromptTokens)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var maxChars = Math.Max(1600, maxPromptTokens * 4);
        var sb = new StringBuilder(Math.Min(maxChars, 10000));
        var sectionsIncluded = 0;

        bool TryAppendSection(string sectionText)
        {
            if (string.IsNullOrWhiteSpace(sectionText)) return false;
            var remaining = maxChars - sb.Length;
            if (remaining < 120) return false;

            if (sectionText.Length <= remaining)
            {
                sb.Append(sectionText);
                if (!sectionText.EndsWith('\n')) sb.AppendLine();
                sectionsIncluded++;
                return true;
            }

            // Trim cleanly at the last complete newline within remaining budget
            var slice = sectionText[..remaining];
            var lastNl = slice.LastIndexOf('\n');
            if (lastNl > 80) slice = slice[..lastNl];
            sb.AppendLine(slice.TrimEnd());
            sectionsIncluded++;
            return true;
        }

        // TIER 1: Core identity, purpose, tech stack, entry points, doc health (always highest priority)
        var t1 = new StringBuilder();
        t1.AppendLine(CultureInfo.InvariantCulture, $"PROJECT: {projectName}");
        t1.AppendLine(CultureInfo.InvariantCulture, $"PURPOSE: {scan.DetectedPurpose ?? "Not documented"}");
        t1.AppendLine(CultureInfo.InvariantCulture, $"TECH STACK: {(scan.TechStack.Count > 0 ? string.Join(", ", scan.TechStack.Take(10)) : "Unknown")}");
        t1.AppendLine(CultureInfo.InvariantCulture, $"PHASE: {scan.Phase} ({scan.InferredPhaseReason})");
        t1.AppendLine(CultureInfo.InvariantCulture, $"REPO STATS: {scan.Paths.Length} files | {scan.DocumentExcerpts.Count} docs | {scan.Modules.Count} modules | DocHealth={scan.DocumentationHealth.Score}% ({scan.DocumentationHealth.Confidence})");
        if (scan.EntryPoints.Count > 0)
            t1.AppendLine(CultureInfo.InvariantCulture, $"ENTRY POINTS: {string.Join(", ", scan.EntryPoints.Take(8))}");
        if (scan.DocumentationHealth.NeedsAttention && scan.DocumentationHealth.Gaps.Count > 0)
        {
            var missing = string.Join(", ", scan.DocumentationHealth.Gaps.Take(5).Select(g => $"{g.FilePath} ({g.Severity})"));
            t1.AppendLine(CultureInfo.InvariantCulture, $"DOC GAPS: {missing}");
        }
        TryAppendSection(t1.ToString());

        // TIER 2: Architectural map — UI Screens, Schema Models + Fields, API Endpoints, Code Modules, Code Gaps
        if (scan.UiScreens.Count > 0 || scan.SchemaModels.Count > 0 || scan.DataEntities.Count > 0 || scan.ApiEndpoints.Count > 0 || scan.Modules.Count > 0)
        {
            var t2 = new StringBuilder();
            if (scan.UiScreens.Count > 0)
                t2.AppendLine(CultureInfo.InvariantCulture, $"UI SCREENS / PAGES ({scan.UiScreens.Count}): {string.Join(", ", scan.UiScreens.Take(16))}");
            if (scan.SchemaModels.Count > 0)
            {
                var modelSummaries = scan.SchemaModels.Take(12).Select(m => m.Fields.Length > 0 ? $"{m.Name}({string.Join(", ", m.Fields.Take(5))})" : m.Name);
                t2.AppendLine(CultureInfo.InvariantCulture, $"DATABASE SCHEMA MODELS: {string.Join("; ", modelSummaries)}");
            }
            else if (scan.DataEntities.Count > 0)
            {
                t2.AppendLine(CultureInfo.InvariantCulture, $"DATA ENTITIES / TABLES: {string.Join(", ", scan.DataEntities.Take(18))}");
            }
            if (scan.ApiEndpoints.Count > 0)
                t2.AppendLine(CultureInfo.InvariantCulture, $"API ENDPOINTS / ROUTES ({scan.ApiEndpoints.Count}): {string.Join(", ", scan.ApiEndpoints.Take(16))}");
            if (scan.CodeGaps.Count > 0)
                t2.AppendLine(CultureInfo.InvariantCulture, $"DETECTED CODE GAPS: {string.Join(" | ", scan.CodeGaps.Take(5))}");
            if (scan.Modules.Count > 0)
            {
                t2.AppendLine("CODE MODULES & SYMBOLS:");
                foreach (var mod in scan.Modules.Take(6))
                {
                    var syms = mod.KeySymbols.Length > 0 ? $" | {string.Join(", ", mod.KeySymbols.Take(6))}" : string.Empty;
                    t2.AppendLine(CultureInfo.InvariantCulture, $"- {mod.Name} ({mod.RootPath}, {mod.FileCount}f): {string.Join(", ", mod.SampleFiles.Take(3))}{syms}");
                }
            }
            TryAppendSection(t2.ToString());
        }

        // TIER 3: Live Git state + existing tracked items (compact deduplication list)
        if (scan.Git.IsGitRepository)
        {
            var t3 = new StringBuilder();
            t3.AppendLine(CultureInfo.InvariantCulture, $"GIT BRANCH: {scan.Git.Branch} ({scan.Git.PendingChangeCount} uncommitted)");
            if (scan.Git.ModifiedFiles.Count > 0 || scan.Git.UntrackedFiles.Count > 0)
            {
                t3.AppendLine("UNCOMMITTED FILES:");
                foreach (var f in scan.Git.ModifiedFiles.Take(8)) t3.AppendLine(CultureInfo.InvariantCulture, $"- M {f}");
                foreach (var f in scan.Git.UntrackedFiles.Take(5)) t3.AppendLine(CultureInfo.InvariantCulture, $"- ? {f}");
            }
            if (scan.Git.RecentCommits.Count > 0)
            {
                t3.AppendLine("RECENT COMMITS:");
                foreach (var c in scan.Git.RecentCommits.Take(8))
                    t3.AppendLine(CultureInfo.InvariantCulture, $"- [{c.Hash}] {c.Subject}");
            }
            if (!string.IsNullOrWhiteSpace(scan.Git.DiffSummary))
            {
                t3.AppendLine("UNCOMMITTED GIT DIFF EXCERPT:");
                t3.AppendLine(scan.Git.DiffSummary.Length <= 600 ? scan.Git.DiffSummary : scan.Git.DiffSummary[..600]);
            }
            TryAppendSection(t3.ToString());
        }

        if (existingMilestones.Count > 0 || existingTasks.Count > 0)
        {
            var tTracked = new StringBuilder();
            if (existingMilestones.Count > 0)
                tTracked.AppendLine(CultureInfo.InvariantCulture, $"EXISTING MILESTONES (skip duplicates): {string.Join(" | ", existingMilestones.Take(12).Select(m => m.Title))}");
            if (existingTasks.Count > 0)
                tTracked.AppendLine(CultureInfo.InvariantCulture, $"EXISTING TASKS (skip duplicates): {string.Join(" | ", existingTasks.Take(20).Select(t => $"[{t.Status}] {t.Title}"))}");
            TryAppendSection(tTracked.ToString());
        }

        // TIER 4: Extracted checklists, TODOs, Stubs, Decisions
        void AppendInsights(string heading, IEnumerable<FolderInsight> items, int cap)
        {
            var arr = items.Take(cap).ToArray();
            if (arr.Length == 0) return;
            var sec = new StringBuilder();
            sec.AppendLine(heading);
            foreach (var item in arr)
                sec.AppendLine(CultureInfo.InvariantCulture, $"- {item.Text} ({item.Source})");
            TryAppendSection(sec.ToString());
        }

        AppendInsights("ACTIVE / IN-PROGRESS:", scan.CurrentItems, 8);
        AppendInsights("BLOCKERS / RISKS:", scan.BlockedItems, 6);
        AppendInsights("NEXT STEPS:", scan.NextSteps, 10);
        AppendInsights("CODE STUBS:", scan.CodeStubs, 5);
        AppendInsights("CODE TODOS:", scan.CodeTodos, 6);
        AppendInsights("COMPLETED:", scan.CompletedItems, 8);
        AppendInsights("DECISIONS:", scan.Decisions, 6);

        // TIER 5: Remaining token budget goes to highest-priority Markdown excerpts
        if (scan.DocumentExcerpts.Count > 0 && maxChars - sb.Length > 260)
        {
            var t5 = new StringBuilder();
            t5.AppendLine("DOC EXCERPTS:");
            var excerptBudget = Math.Min(2200, maxChars - sb.Length - 60);
            foreach (var doc in scan.DocumentExcerpts.Take(4))
            {
                if (excerptBudget < 160) break;
                var takeLen = Math.Min(Math.Min(550, excerptBudget), doc.Text.Length);
                t5.AppendLine(CultureInfo.InvariantCulture, $"[{doc.Source}] {doc.Text[..takeLen]}");
                excerptBudget -= takeLen + doc.Source.Length + 6;
            }
            TryAppendSection(t5.ToString());
        }

        var dossier = sb.ToString().TrimEnd();
        var stats = new TokenBudgetStats(
            EstimateTokens(dossier),
            maxPromptTokens,
            scan.Paths.Length,
            sectionsIncluded);
        return (dossier, stats);
    }
}
