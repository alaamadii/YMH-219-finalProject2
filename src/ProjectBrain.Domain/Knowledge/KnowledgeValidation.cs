namespace ProjectBrain.Domain.Knowledge;

internal static class KnowledgeValidation
{
    public static Guid Project(Guid id) => id != Guid.Empty ? id : throw new ArgumentException("Project ID is required.", nameof(id));
    public static string Required(string? value, string field, int max)
    {
        ArgumentNullException.ThrowIfNull(value, field);
        var text = value.Trim();
        if (text.Length == 0 || text.Length > max)
            throw new ArgumentException($"{field} must contain 1 to {max} characters.", field);
        return text;
    }
    public static string Optional(string? value, string field, int max)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length > max) throw new ArgumentException($"{field} exceeds {max} characters.", field);
        return text;
    }
    public static DateTimeOffset Timestamp(DateTimeOffset? now, DateTimeOffset previous)
    {
        var utc = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();
        if (utc < previous) throw new ArgumentOutOfRangeException(nameof(now), "Update time cannot move backwards.");
        return utc;
    }
    public static T ValidEnum<T>(T value) where T : struct, Enum =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
}
