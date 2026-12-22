using System.Diagnostics;

namespace ProjectBrain.Application.Folders;

public sealed record GitCommitInfo(string Hash, string Date, string Subject);

public sealed record GitWorkspaceSnapshot(
    bool IsGitRepository,
    string? Branch,
    IReadOnlyList<GitCommitInfo> RecentCommits,
    IReadOnlyList<string> ModifiedFiles,
    IReadOnlyList<string> UntrackedFiles,
    string DiffSummary = "",
    string LastCommitSummary = "")
{
    public static GitWorkspaceSnapshot None { get; } = new(false, null, [], [], []);
    public int PendingChangeCount => ModifiedFiles.Count + UntrackedFiles.Count;
}

/// <summary>
/// Safely inspects local Git metadata (branch, recent commits, working tree changes)
/// without shell invocation, falling back cleanly when git is unavailable or the folder is not a repository.
/// </summary>
public static class GitWorkspaceInspector
{
    public static GitWorkspaceSnapshot Inspect(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            return GitWorkspaceSnapshot.None;

        if (!HasGitMetadataInHierarchy(rootPath))
            return GitWorkspaceSnapshot.None;

        var inside = RunGit(rootPath, "rev-parse", "--is-inside-work-tree");
        if (!string.Equals(inside?.Trim(), "true", StringComparison.OrdinalIgnoreCase))
            return GitWorkspaceSnapshot.None;

        var branch = RunGit(rootPath, "rev-parse", "--abbrev-ref", "HEAD")?.Trim();
        if (string.IsNullOrWhiteSpace(branch)) branch = "HEAD";

        var commits = new List<GitCommitInfo>();
        var logOutput = RunGit(rootPath, "log", "-n", "15", "--date=short", "--pretty=format:%h%x1f%ad%x1f%s");
        if (!string.IsNullOrWhiteSpace(logOutput))
        {
            foreach (var raw in logOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = raw.Trim().Split('\x1f');
                if (parts.Length >= 3)
                    commits.Add(new GitCommitInfo(parts[0].Trim(), parts[1].Trim(), parts[2].Trim()));
            }
        }

        var modified = new List<string>();
        var untracked = new List<string>();
        var statusOutput = RunGit(rootPath, "status", "--porcelain=v1", "-uall");
        if (!string.IsNullOrWhiteSpace(statusOutput))
        {
            foreach (var raw in statusOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (raw.Length < 4) continue;
                var code = raw[..2];
                var file = raw[3..].Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(file)) continue;
                if (code == "??")
                {
                    if (untracked.Count < 25) untracked.Add(file);
                }
                else
                {
                    if (modified.Count < 25) modified.Add(file);
                }
            }
        }

        var diffSummary = string.Empty;
        if (modified.Count > 0)
        {
            var stat = RunGit(rootPath, "diff", "--stat", "--no-color") ?? string.Empty;
            var hunks = RunGit(rootPath, "diff", "--unified=0", "--no-color") ?? string.Empty;
            var compactLines = hunks.Split('\n')
                .Select(l => l.TrimEnd('\r'))
                .Where(l => l.StartsWith("diff --git ", StringComparison.Ordinal) ||
                            l.StartsWith("@@ ", StringComparison.Ordinal) ||
                            (l.StartsWith('+') && !l.StartsWith("+++", StringComparison.Ordinal)) ||
                            (l.StartsWith('-') && !l.StartsWith("---", StringComparison.Ordinal)))
                .Take(32);
            var combined = $"{stat.Trim()}\n{string.Join('\n', compactLines)}".Trim();
            diffSummary = combined.Length <= 1800 ? combined : combined[..1800];
        }

        var lastCommitSummary = string.Empty;
        if (commits.Count > 0)
        {
            var showStat = RunGit(rootPath, "show", "--stat", "--oneline", "--no-color", "-n", "1") ?? string.Empty;
            var lines = showStat.Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(8);
            lastCommitSummary = string.Join('\n', lines).Trim();
        }

        return new GitWorkspaceSnapshot(true, branch, commits, modified, untracked, diffSummary, lastCommitSummary);
    }

    private static bool HasGitMetadataInHierarchy(string rootPath)
    {
        try
        {
            var userProfile = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            var tempRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
            var dir = new DirectoryInfo(Path.GetFullPath(rootPath));
            var depth = 0;
            while (dir is not null && depth < 6)
            {
                var current = Path.TrimEndingDirectorySeparator(dir.FullName);
                if (string.Equals(current, userProfile, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(current, tempRoot, StringComparison.OrdinalIgnoreCase))
                    return false;

                var dotGit = Path.Combine(current, ".git");
                if (Directory.Exists(dotGit) || File.Exists(dotGit))
                    return true;
                dir = dir.Parent;
                depth++;
            }
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static string? RunGit(string workingDirectory, params string[] args)
    {
        try
        {
            var startInfo = new ProcessStartInfo("git")
            {
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var arg in args)
                startInfo.ArgumentList.Add(arg);

            using var process = Process.Start(startInfo);
            if (process is null) return null;

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(2500))
            {
                try { process.Kill(entireProcessTree: true); } catch (Exception) { /* best effort */ }
                return null;
            }

            _ = errorTask.GetAwaiter().GetResult();
            return process.ExitCode == 0 ? outputTask.GetAwaiter().GetResult() : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }
}
