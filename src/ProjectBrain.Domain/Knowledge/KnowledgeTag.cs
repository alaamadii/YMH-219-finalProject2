namespace ProjectBrain.Domain.Knowledge;

/// <summary>Normalized project knowledge label; stored lowercase for stable equality.</summary>
public sealed record KnowledgeTag
{
    public const int MaximumLength = 40;

    public KnowledgeTag(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalized = name.Trim().ToLowerInvariant();
        if (normalized.Length is < 1 or > MaximumLength)
            throw new ArgumentException($"Tag must contain 1 to {MaximumLength} characters.", nameof(name));
        if (normalized.Any(character =>
                !(char.IsLetterOrDigit(character) || character is '-' or '_' or '.')))
            throw new ArgumentException("Tags may contain letters, numbers, hyphens, underscores, and periods.", nameof(name));
        Name = normalized;
    }

    public string Name { get; }

    public override string ToString() => Name;
}
