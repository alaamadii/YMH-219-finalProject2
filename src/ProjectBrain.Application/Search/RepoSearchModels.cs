using ProjectBrain.Application.Folders;

namespace ProjectBrain.Application.Search;

public sealed record RepoSearchHit(
    string RelativePath,
    int StartLine,
    int EndLine,
    string Kind,
    string SymbolOrHeading,
    string Snippet,
    double Score)
{
    public string Citation => StartLine > 0 ? $"{RelativePath}:{StartLine}-{EndLine}" : RelativePath;
}

public sealed record RepoIndexStats(
    int IndexedFiles,
    int TotalChunks,
    int UpdatedFiles,
    long ElapsedMs);

public sealed record RepoAssistantAnswer(
    string Answer,
    string Provider,
    string Model,
    int EstimatedPromptTokens,
    IReadOnlyList<RepoSearchHit> Citations,
    string? Notice = null);

/// <summary>
/// Local, zero-server full-text search index (SQLite FTS5) over a repository's source code,
/// schemas, routes, Markdown docs, and Git state for high-precision, low-token RAG retrieval.
/// </summary>
public interface IRepoSearchIndex
{
    Task<RepoIndexStats> EnsureIndexedAsync(FolderAnalysis scan, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RepoSearchHit>> SearchAsync(
        string rootPath,
        string query,
        int topK = 6,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Answers developer questions about a linked repository strictly grounded in retrieved
/// FTS5 code/doc chunks and structural signals (zero hallucinated files).
/// </summary>
public interface IRepoAssistant
{
    Task<RepoAssistantAnswer> AskAsync(
        string projectName,
        FolderAnalysis scan,
        string question,
        string? preferredModel = null,
        bool useLocalAi = true,
        CancellationToken cancellationToken = default);
}
