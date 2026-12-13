using System.Globalization;
using System.Text;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Domain.Knowledge;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Onboarding;

/// <summary>Creates a deterministic project brief from persisted, explicitly selected records.</summary>
public static class ProjectBriefGenerator
{
    public static ProjectBrief Generate(
        OnboardingPackage package,
        IReadOnlyList<NextAction> nextActions,
        string? setupInstructions = null)
    {
        ArgumentNullException.ThrowIfNull(nextActions);
        var existingFindings = OnboardingPackageValidator.Validate(package);
        var findings = new List<SecretRiskFinding>(existingFindings);
        var knownTaskIds = package.Tasks.Select(task => task.Id).ToHashSet();
        if (nextActions.Any(action => action is null || !knownTaskIds.Contains(action.TaskId)))
            throw new ArgumentException("Every next action must reference a task in the package.", nameof(nextActions));
        var setup = SecretRiskRedactor.Redact((setupInstructions ?? string.Empty).Trim(), "Setup instructions");
        findings.AddRange(setup.Findings);

        var completed = package.Tasks.Count(task => task.Status == PlanningTaskStatus.Completed);
        var verified = package.Tasks.Count(task => task.Status == PlanningTaskStatus.Verified);
        var blockers = package.Tasks.Where(task => task.Status == PlanningTaskStatus.Blocked).ToArray();
        var builder = new StringBuilder();
        builder.AppendLine(CultureInfo.InvariantCulture, $"# {package.Project.Name} — Project brief");
        builder.AppendLine();
        builder.AppendLine("## Purpose");
        builder.AppendLine(string.IsNullOrWhiteSpace(package.Project.Description)
            ? "Purpose has not been recorded."
            : package.Project.Description);
        builder.AppendLine();
        builder.AppendLine("## Current state");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Lifecycle: {package.Project.Lifecycle}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Development phase: {package.Project.DevelopmentPhase ?? ProjectBrain.Domain.Projects.ProjectDevelopmentPhase.Unknown}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Tasks: {package.Tasks.Count}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Completed: {completed}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Verified: {verified}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Milestones: {package.Milestones.Count}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Last recorded project update: {package.Project.UpdatedAtUtc:yyyy-MM-dd HH:mm} UTC");

        builder.AppendLine();
        builder.AppendLine("## Blockers");
        if (blockers.Length == 0) builder.AppendLine("No blocked task is recorded.");
        foreach (var blocker in blockers)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- {blocker.Title}: {blocker.BlockReason}");

        builder.AppendLine();
        builder.AppendLine("## Important decisions");
        var importantDecisions = package.Decisions
            .Where(decision => decision.Status is DecisionStatus.Accepted or DecisionStatus.Superseded)
            .OrderBy(decision => decision.Title, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (importantDecisions.Length == 0) builder.AppendLine("No accepted technical decision is recorded.");
        foreach (var decision in importantDecisions)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- {decision.Title} ({decision.Status}): {decision.Rationale}");

        builder.AppendLine();
        builder.AppendLine("## Architecture and project knowledge");
        if (package.Knowledge.Count == 0) builder.AppendLine("No knowledge entry is recorded.");
        foreach (var item in package.Knowledge.OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase))
            builder.AppendLine(CultureInfo.InvariantCulture, $"- {item.Title}: {item.Content}");

        builder.AppendLine();
        builder.AppendLine("## Setup");
        builder.AppendLine(setup.Value.Length == 0 ? "Setup instructions have not been recorded." : setup.Value);

        builder.AppendLine();
        builder.AppendLine("## Suggested next actions");
        if (nextActions.Count == 0) builder.AppendLine("No actionable task is currently suggested.");
        foreach (var action in nextActions)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- {action.Title} [{action.Kind}]: {action.Explanation}");

        builder.AppendLine();
        builder.AppendLine("This brief is generated deterministically from recorded project data. Evidence links and user-entered Verified states are not independent proof that work succeeded.");
        return new ProjectBrief(builder.ToString().TrimEnd(), findings.AsReadOnly());
    }
}
