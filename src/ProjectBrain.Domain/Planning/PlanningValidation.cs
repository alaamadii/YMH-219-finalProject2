namespace ProjectBrain.Domain.Planning;

internal static class PlanningValidation
{
    public static Guid ProjectId(Guid value)
        => value != Guid.Empty ? value : throw new ArgumentException("Project ID is required.", nameof(value));

    public static string Required(string? value, string parameterName, int maximum)
    {
        if (value is null) throw new ArgumentNullException(parameterName);
        var trimmed = value.Trim();
        if (trimmed.Length == 0 || trimmed.Length > maximum)
            throw new ArgumentException($"Value must contain 1 to {maximum} characters.", parameterName);
        return trimmed;
    }

    public static string Optional(string? value, string parameterName, int maximum)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length > maximum)
            throw new ArgumentException($"Value cannot exceed {maximum} characters.", parameterName);
        return trimmed;
    }

    public static T EnumValue<T>(T value) where T : struct, Enum
        => Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));

    public static DateTimeOffset Utc(DateTimeOffset value, DateTimeOffset minimum)
    {
        var utc = value.ToUniversalTime();
        if (utc < minimum)
            throw new ArgumentOutOfRangeException(nameof(value), "Update timestamp cannot move backwards.");
        return utc;
    }
}
