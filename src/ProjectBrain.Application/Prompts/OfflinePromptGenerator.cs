using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using ProjectBrain.Application.Planning;

namespace ProjectBrain.Application.Prompts;

/// <summary>Creates reproducible local prompts without contacting or invoking an AI provider.</summary>
public static partial class OfflinePromptGenerator
{
    private const int MaximumTasks = 50;
    private const int MaximumContextItems = 100;
    private const int MaximumInputCharacters = 60_000;

    public static PromptDraft Generate(PromptDraftRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(request);

        var findings = new List<SecretRiskFinding>();
        var projectName = Redact(request.ProjectName.Trim(), "Project name", findings);
        var projectDescription = Redact((request.ProjectDescription ?? string.Empty).Trim(), "Project description", findings);
        var additional = Redact((request.AdditionalInstructions ?? string.Empty).Trim(), "Additional instructions", findings);

        var builder = new StringBuilder();
        builder.AppendLine(CultureInfo.InvariantCulture, $"# {TypeTitle(request.Type)}");
        builder.AppendLine();
        builder.AppendLine("You are working on one explicitly selected software project. Use only the supplied context, state assumptions, and do not claim that code, tests, commands, or verification were performed unless the user supplies evidence.");
        builder.AppendLine();
        builder.AppendLine("## Project");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Name: {projectName}");
        if (projectDescription.Length > 0)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Description: {projectDescription}");

        builder.AppendLine();
        builder.AppendLine("## Selected tasks");
        if (request.Tasks.Count == 0)
        {
            builder.AppendLine("- No task was selected; ask for the missing objective before proposing implementation details.");
        }
        else
        {
            foreach (var task in request.Tasks.OrderBy(task => task.Title, StringComparer.OrdinalIgnoreCase).ThenBy(task => task.Id))
            {
                var title = Redact(task.Title, $"Task {task.Id} title", findings);
                var description = Redact(task.Description, $"Task {task.Id} description", findings);
                builder.AppendLine(CultureInfo.InvariantCulture, $"### [Task {task.Id}] {title}");
                builder.AppendLine(CultureInfo.InvariantCulture, $"Status: {task.Status}; Priority: {task.Priority}; Due: {FormatDueDate(task.DueAtUtc)}");
                if (description.Length > 0) builder.AppendLine(description);
                if (!string.IsNullOrWhiteSpace(task.BlockReason))
                    builder.AppendLine(CultureInfo.InvariantCulture, $"Blocker: {Redact(task.BlockReason, $"Task {task.Id} blocker", findings)}");
                builder.AppendLine();
            }
        }

        builder.AppendLine("## Selected context");
        if (request.Context.Count == 0)
        {
            builder.AppendLine("- No additional knowledge, decision, or evidence context was selected.");
        }
        else
        {
            foreach (var item in request.Context)
            {
                var source = Redact(item.Source.Trim(), $"Context source '{item.Title}'", findings);
                var title = Redact(item.Title.Trim(), $"Context title from {source}", findings);
                var content = Redact(item.Content.Trim(), $"Context '{title}'", findings);
                builder.AppendLine(CultureInfo.InvariantCulture, $"### [{source}] {title}");
                builder.AppendLine(content);
                builder.AppendLine();
            }
        }

        builder.AppendLine("## Required approach");
        foreach (var instruction in TypeInstructions(request.Type))
            builder.AppendLine(CultureInfo.InvariantCulture, $"- {instruction}");
        builder.AppendLine("- Preserve project boundaries and distinguish Completed from Verified.");
        builder.AppendLine("- Identify missing information instead of inventing repository state or evidence.");
        builder.AppendLine("- Finish with concrete validation steps and remaining risks.");

        if (additional.Length > 0)
        {
            builder.AppendLine();
            builder.AppendLine("## Additional user instructions");
            builder.AppendLine(additional);
        }

        builder.AppendLine();
        builder.AppendLine("This is a locally generated draft. Review and edit it before copying or sending it anywhere.");
        return new PromptDraft(builder.ToString().TrimEnd(), findings.AsReadOnly());
    }

    private static void Validate(PromptDraftRequest request)
    {
        if (request.ProjectId == Guid.Empty)
            throw new ArgumentException("Project ID is required.", nameof(request));
        if (!Enum.IsDefined(request.Type))
            throw new ArgumentOutOfRangeException(nameof(request));
        ArgumentNullException.ThrowIfNull(request.ProjectName);
        ArgumentNullException.ThrowIfNull(request.Tasks);
        ArgumentNullException.ThrowIfNull(request.Context);
        if (request.ProjectName.Trim().Length is 0 or > 120)
            throw new ArgumentException("Project name must contain 1 to 120 characters.", nameof(request));
        if ((request.ProjectDescription ?? string.Empty).Length > 2_000)
            throw new ArgumentException("Project description is too long.", nameof(request));
        if (request.Tasks.Count > MaximumTasks)
            throw new ArgumentException($"At most {MaximumTasks} tasks can be included.", nameof(request));
        if (request.Context.Count > MaximumContextItems)
            throw new ArgumentException($"At most {MaximumContextItems} context items can be included.", nameof(request));
        if (request.Tasks.Any(task => task is null || task.ProjectId != request.ProjectId))
            throw new ArgumentException("Every selected task must belong to the selected project.", nameof(request));
        if (request.Tasks.Select(task => task.Id).Distinct().Count() != request.Tasks.Count)
            throw new ArgumentException("Selected tasks must be unique.", nameof(request));
        if (request.Context.Any(item => item is null || string.IsNullOrWhiteSpace(item.Source) ||
            string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Content)))
            throw new ArgumentException("Context source, title, and content are required.", nameof(request));

        var size = request.ProjectName.Length +
            (request.ProjectDescription?.Length ?? 0) +
            (request.AdditionalInstructions?.Length ?? 0) +
            request.Tasks.Sum(task => task.Title.Length + task.Description.Length + (task.BlockReason?.Length ?? 0)) +
            request.Context.Sum(item => item.Source.Length + item.Title.Length + item.Content.Length);
        if (size > MaximumInputCharacters)
            throw new ArgumentException($"Selected prompt context exceeds {MaximumInputCharacters} characters.", nameof(request));
    }

    private static string Redact(string value, string source, List<SecretRiskFinding> findings)
    {
        var redacted = value;
        foreach (var rule in SecretRules)
        {
            if (!rule.Pattern.IsMatch(redacted)) continue;
            findings.Add(new SecretRiskFinding(rule.Kind, source));
            redacted = rule.Pattern.Replace(redacted, "[REDACTED SECRET RISK]");
        }
        return redacted;
    }

    private static string FormatDueDate(DateTimeOffset? dueAtUtc)
        => dueAtUtc?.ToUniversalTime().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "none";

    private static string TypeTitle(PromptType type) => type switch
    {
        PromptType.Feature => "Feature implementation prompt",
        PromptType.BugFix => "Bug-fix prompt",
        PromptType.Refactor => "Refactoring prompt",
        PromptType.Tests => "Test implementation prompt",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static IReadOnlyList<string> TypeInstructions(PromptType type) => type switch
    {
        PromptType.Feature =>
        [
            "Restate the intended user behavior and acceptance conditions.",
            "Trace the affected architecture boundaries before changing code.",
            "Implement the smallest complete vertical slice with tests and documentation."
        ],
        PromptType.BugFix =>
        [
            "Reproduce or characterize the failure before changing behavior.",
            "Explain the root cause and add a regression test.",
            "Keep the fix scoped and verify adjacent failure paths."
        ],
        PromptType.Refactor =>
        [
            "State the behavior that must remain unchanged.",
            "Make incremental structural changes with regression coverage.",
            "Do not mix unrelated feature behavior into the refactor."
        ],
        PromptType.Tests =>
        [
            "Identify the contract, edge cases, and failure modes under test.",
            "Prefer deterministic tests at the lowest reliable boundary.",
            "Report what the tests prove and what still requires manual verification."
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static readonly SecretRule[] SecretRules =
    [
        new("OpenAI-style API key", OpenAiKeyPattern()),
        new("GitHub token", GitHubTokenPattern()),
        new("AWS access key", AwsAccessKeyPattern()),
        new("Private key material", PrivateKeyPattern()),
        new("Credential assignment", CredentialAssignmentPattern())
    ];

    private sealed record SecretRule(string Kind, Regex Pattern);

    [GeneratedRegex(@"\bsk-[A-Za-z0-9_-]{16,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex OpenAiKeyPattern();

    [GeneratedRegex(@"\bgh[pousr]_[A-Za-z0-9]{20,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex GitHubTokenPattern();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b", RegexOptions.CultureInvariant)]
    private static partial Regex AwsAccessKeyPattern();

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----", RegexOptions.CultureInvariant)]
    private static partial Regex PrivateKeyPattern();

    [GeneratedRegex(@"(?i)\b(api[_-]?key|token|password|secret)\s*[:=]\s*[^\s,;]{6,}", RegexOptions.CultureInvariant)]
    private static partial Regex CredentialAssignmentPattern();
}
