using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectBrain.Application.Onboarding;

namespace ProjectBrain.Infrastructure.Onboarding;

/// <summary>Strict, bounded JSON transport for one project onboarding package.</summary>
public sealed class JsonOnboardingPackageCodec : IOnboardingPackageCodec
{
    public const long MaximumPackageBytes = 5 * 1024 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        AllowTrailingCommas = false,
        MaxDepth = 64,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    public async Task WriteAsync(
        OnboardingPackage package,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.SchemaVersion != OnboardingPackageValidator.CurrentSchemaVersion)
            throw new InvalidDataException("New exports must use the current onboarding schema version.");
        var findings = OnboardingPackageValidator.Validate(package);
        if (findings.Count > 0)
            throw new InvalidDataException("Package still contains recognized secret risks and cannot be written.");
        var path = ValidatePath(destinationPath, mustExist: false);
        var directory = Path.GetDirectoryName(path)
            ?? throw new ArgumentException("Export path must have a parent directory.", nameof(destinationPath));
        Directory.CreateDirectory(directory);

        var created = false;
        try
        {
            await using var stream = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            created = true;
            await JsonSerializer.SerializeAsync(stream, package, SerializerOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
            if (stream.Length > MaximumPackageBytes)
                throw new InvalidDataException($"Package exceeds {MaximumPackageBytes} bytes.");
        }
        catch
        {
            if (created && File.Exists(path)) File.Delete(path);
            throw;
        }
    }

    public async Task<OnboardingPackage> ReadAsync(
        string sourcePath,
        CancellationToken cancellationToken = default)
    {
        var path = ValidatePath(sourcePath, mustExist: true);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Import source cannot be a symbolic link or reparse point.");
        var information = new FileInfo(path);
        if (information.Length is 0 or > MaximumPackageBytes)
            throw new InvalidDataException($"Package must contain 1 to {MaximumPackageBytes} bytes.");

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var document = await JsonDocument.ParseAsync(
            stream,
            new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 64
            },
            cancellationToken);
        var package = document.RootElement.Deserialize<OnboardingPackage>(SerializerOptions)
            ?? throw new InvalidDataException("Package contains no onboarding document.");
        if (package.SchemaVersion == OnboardingPackageValidator.MinimumSupportedSchemaVersion &&
            document.RootElement.TryGetProperty(nameof(OnboardingPackage.KnowledgeTags), out _))
            throw new InvalidDataException("Schema v1 cannot contain a KnowledgeTags field.");
        if (package.SchemaVersion < OnboardingPackageValidator.CurrentSchemaVersion &&
            document.RootElement.TryGetProperty(nameof(OnboardingPackage.Project), out var project) &&
            (project.TryGetProperty(nameof(OnboardingProject.DevelopmentPhase), out _) ||
             project.TryGetProperty(nameof(OnboardingProject.DevelopmentPhaseUpdatedAtUtc), out _)))
            throw new InvalidDataException("Legacy schemas cannot contain development phase fields.");
        _ = OnboardingPackageValidator.Validate(package);
        return package;
    }

    private static string ValidatePath(string path, bool mustExist)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(fullPath), ".json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Onboarding packages must use the .json extension.", nameof(path));
        if (mustExist && !File.Exists(fullPath))
            throw new FileNotFoundException("Onboarding package was not found.", fullPath);
        return fullPath;
    }
}
