using System.Text.RegularExpressions;

namespace ProjectBrain.Application.Prompts;

public sealed record RedactedText(string Value, IReadOnlyList<SecretRiskFinding> Findings);

/// <summary>Conservative local pattern matching; it cannot guarantee that text is secret-free.</summary>
public static partial class SecretRiskRedactor
{
    public static RedactedText Redact(string value, string source)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        var findings = new List<SecretRiskFinding>();
        var redacted = value;
        foreach (var rule in SecretRules)
        {
            if (!rule.Pattern.IsMatch(redacted)) continue;
            findings.Add(new SecretRiskFinding(rule.Kind, source));
            redacted = rule.Pattern.Replace(redacted, "[REDACTED SECRET RISK]");
        }
        return new RedactedText(redacted, findings.AsReadOnly());
    }

    private static readonly SecretRule[] SecretRules =
    [
        new("OpenAI-style API key", OpenAiKeyPattern()),
        new("GitHub token", GitHubTokenPattern()),
        new("AWS access key", AwsAccessKeyPattern()),
        new("Private key block", PrivateBlockPattern()),
        new("Private key material", PrivateKeyPattern()),
        new("Bearer credential", BearerPattern()),
        new("Connection credential", UserInfoPattern()),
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

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z)", RegexOptions.CultureInvariant)]
    private static partial Regex PrivateBlockPattern();

    [GeneratedRegex(@"(?i)\bbearer\s+[^\s,;]+", RegexOptions.CultureInvariant)]
    private static partial Regex BearerPattern();

    [GeneratedRegex(@"://[^\s/:@]+:[^\s/@]+@", RegexOptions.CultureInvariant)]
    private static partial Regex UserInfoPattern();
}
