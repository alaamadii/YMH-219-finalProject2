using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Application.Search;

namespace ProjectBrain.Infrastructure.Search;

/// <summary>
/// Incremental SQLite FTS5 (BM25) repository code &amp; documentation index stored locally
/// outside the main transactional database so large codebases can be searched in milliseconds
/// and fed to local LLMs using minimal, surgical token budgets.
/// </summary>
public sealed partial class LocalRepoSearchIndex : IRepoSearchIndex
{
    private const int MaxIndexedFiles = 550;
    private const int MaxFileChars = 48_000;
    private const int ChunkLineSize = 32;
    private const int ChunkLineOverlap = 6;

    private static readonly HashSet<string> IndexableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".java", ".go", ".rs", ".sql", ".prisma", ".md", ".csproj", ".slnx", ".yml", ".yaml", ".vue", ".svelte", ".dart", ".kt", ".php", ".rb"
    };

    private readonly string indexRootDirectory;

    [GeneratedRegex(@"\b(?:class|interface|record|enum|struct|model|function|def|export\s+(?:default\s+)?(?:async\s+)?(?:function|const|class)|public\s+(?:static\s+|async\s+|sealed\s+)*[\w<>\[\]?]+\s+)(?<name>[A-Za-z_][A-Za-z0-9_]{2,48})", RegexOptions.Compiled)]
    private static partial Regex ChunkSymbolRegex();

    public LocalRepoSearchIndex(string? indexRootDirectory = null)
    {
        this.indexRootDirectory = string.IsNullOrWhiteSpace(indexRootDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectBrainLite", "search-index")
            : indexRootDirectory;
    }

    public async Task<RepoIndexStats> EnsureIndexedAsync(FolderAnalysis scan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scan);
        if (string.IsNullOrWhiteSpace(scan.Root) || !Directory.Exists(scan.Root))
            return new RepoIndexStats(0, 0, 0, 0);

        var sw = Stopwatch.StartNew();
        Directory.CreateDirectory(indexRootDirectory);
        var dbPath = GetIndexDbPath(scan.Root);

        await using var conn = new SqliteConnection($"Data Source={dbPath};Pooling=False");
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await EnsureSchemaAsync(conn, cancellationToken).ConfigureAwait(false);

        var existingMeta = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        await using (var readCmd = conn.CreateCommand())
        {
            readCmd.CommandText = "SELECT path, mtime_ticks FROM indexed_files;";
            await using var reader = await readCmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                existingMeta[reader.GetString(0)] = reader.GetInt64(1);
        }

        var candidates = scan.Paths
            .Where(IsIndexablePath)
            .OrderBy(GetIndexPriority)
            .ThenBy(p => p.Length)
            .Take(MaxIndexedFiles)
            .ToArray();
        var candidateSet = new HashSet<string>(candidates, StringComparer.OrdinalIgnoreCase);

        var updatedFiles = 0;
        await using var tx = await conn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // Remove deleted/excluded files
        foreach (var stalePath in existingMeta.Keys.Where(p => !p.StartsWith("__git__/", StringComparison.Ordinal) && !candidateSet.Contains(p)).ToArray())
        {
            await DeletePathAsync(conn, (SqliteTransaction)tx, stalePath, cancellationToken).ConfigureAwait(false);
        }

        // Index new or modified files incrementally
        foreach (var relPath in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fullPath = Path.Combine(scan.Root, relPath);
            if (!File.Exists(fullPath)) continue;

            long mtime;
            try
            {
                var info = new FileInfo(fullPath);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > 512_000) continue;
                mtime = info.LastWriteTimeUtc.Ticks;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (existingMeta.TryGetValue(relPath, out var savedTicks) && savedTicks == mtime)
                continue;

            string content;
            try
            {
                content = await ReadBoundedTextAsync(fullPath, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            await DeletePathAsync(conn, (SqliteTransaction)tx, relPath, cancellationToken).ConfigureAwait(false);
            var kind = ClassifyKind(relPath);
            foreach (var chunk in SplitIntoChunks(relPath, kind, content))
                await InsertChunkAsync(conn, (SqliteTransaction)tx, chunk, cancellationToken).ConfigureAwait(false);

            await UpsertFileMetaAsync(conn, (SqliteTransaction)tx, relPath, mtime, cancellationToken).ConfigureAwait(false);
            updatedFiles++;
        }

        // Refresh Git & structural summary virtual chunks
        await DeletePathAsync(conn, (SqliteTransaction)tx, "__git__/status-and-commits", cancellationToken).ConfigureAwait(false);
        if (scan.Git.IsGitRepository)
        {
            var gitText = new StringBuilder();
            gitText.AppendLine(CultureInfo.InvariantCulture, $"Git branch: {scan.Git.Branch} ({scan.Git.PendingChangeCount} uncommitted)");
            if (scan.Git.ModifiedFiles.Count > 0)
                gitText.AppendLine(CultureInfo.InvariantCulture, $"Modified files: {string.Join(", ", scan.Git.ModifiedFiles)}");
            if (scan.Git.UntrackedFiles.Count > 0)
                gitText.AppendLine(CultureInfo.InvariantCulture, $"Untracked files: {string.Join(", ", scan.Git.UntrackedFiles)}");
            foreach (var c in scan.Git.RecentCommits.Take(12))
                gitText.AppendLine(CultureInfo.InvariantCulture, $"Commit {c.Hash} ({c.Date}): {c.Subject}");
            if (!string.IsNullOrWhiteSpace(scan.Git.DiffSummary))
            {
                gitText.AppendLine("Current uncommitted diff:");
                gitText.AppendLine(scan.Git.DiffSummary);
            }
            await InsertChunkAsync(
                conn,
                (SqliteTransaction)tx,
                new IndexChunk("__git__/status-and-commits", 1, 1, "git", $"branch:{scan.Git.Branch}", gitText.ToString()),
                cancellationToken).ConfigureAwait(false);
        }

        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

        int totalChunks;
        await using (var countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM repo_chunks;";
            totalChunks = Convert.ToInt32(await countCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        sw.Stop();
        return new RepoIndexStats(candidates.Length, totalChunks, updatedFiles, sw.ElapsedMilliseconds);
    }

    public async Task<IReadOnlyList<RepoSearchHit>> SearchAsync(
        string rootPath,
        string query,
        int topK = 6,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || string.IsNullOrWhiteSpace(query))
            return [];

        var dbPath = GetIndexDbPath(rootPath);
        if (!File.Exists(dbPath))
            return [];

        var ftsQuery = BuildFtsMatchQuery(query);
        if (string.IsNullOrWhiteSpace(ftsQuery))
            return [];

        var hits = new List<RepoSearchHit>();
        await using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;Pooling=False");
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT path, start_line, end_line, kind, symbol, content, bm25(repo_chunks, 2.0, 1.5, 1.0) AS rank
            FROM repo_chunks
            WHERE repo_chunks MATCH $q
            ORDER BY rank
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$q", ftsQuery);
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(topK * 2, 4, 24));

        var keywords = ftsQuery.Split(" OR ", StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.Trim('"', '*')).ToArray();
        var perFileCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var path = reader.GetString(0);
            perFileCount.TryGetValue(path, out var seenInFile);
            if (seenInFile >= 2) continue; // Keep diversity across files!
            perFileCount[path] = seenInFile + 1;

            var startLine = reader.GetInt32(1);
            var endLine = reader.GetInt32(2);
            var kind = reader.GetString(3);
            var symbol = reader.GetString(4);
            var rawContent = reader.GetString(5);
            var score = -reader.GetDouble(6); // bm25 returns negative scores; negate so higher = better

            var redacted = SecretRiskRedactor.Redact(rawContent, path).Value;
            var snippet = redacted;
            if (redacted.Length > 900)
            {
                var best = redacted.Split('\n').MaxBy(line =>
                    keywords.Count(term => line.Contains(term, StringComparison.OrdinalIgnoreCase)))!;
                var offset = redacted.IndexOf(best, StringComparison.Ordinal);
                var start = Math.Clamp(offset - 250, 0, redacted.Length - 900);
                snippet = redacted.Substring(start, 900);
            }
            hits.Add(new RepoSearchHit(path, startLine, endLine, kind, symbol, snippet, Math.Round(score, 2)));
            if (hits.Count >= topK) break;
        }

        return hits;
    }

    internal static string BuildFtsMatchQuery(string rawQuery)
    {
        var words = Regex.Matches(rawQuery, @"[\p{L}\p{N}_]{2,36}")
            .Select(m => m.Value.ToLowerInvariant())
            .Where(t => !StopWords.Contains(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(40)
            .ToArray();
        var tokens = words.SelectMany(ExpandArabic).Take(10).Concat(words)
            .Distinct(StringComparer.Ordinal).Take(20)
            .ToArray();

        if (tokens.Length == 0) return string.Empty;
        // Use OR between prefix-matched terms so multilingual & multi-term queries still retrieve best BM25 matches
        return string.Join(" OR ", tokens.Select(t => $"\"{t.Replace("\"", "", StringComparison.Ordinal)}\"*"));
    }

    private static string[] ExpandArabic(string word)
    {
        foreach (var prefix in ArabicPrefixes)
            if (word.StartsWith(prefix, StringComparison.Ordinal) &&
                ArabicTerms.TryGetValue(word[prefix.Length..], out var terms))
                return terms;
        return [];
    }

    private static readonly string[] ArabicPrefixes = ["", "ال", "بال", "وال", "لل"];
    private static readonly Dictionary<string, string[]> ArabicTerms = new(StringComparer.Ordinal)
    {
        ["إشعارات"] = ["notification", "notify"],
        ["اشعارات"] = ["notification", "notify"],
        ["إشعار"] = ["notification", "notify"],
        ["بريد"] = ["email", "mail", "smtp"],
        ["دخول"] = ["login", "auth", "signin"],
        ["جلسة"] = ["session", "token"],
        ["حسابه"] = ["account", "session", "token"],
        ["حساب"] = ["account"],
        ["توكن"] = ["token"],
        ["تجديد"] = ["refresh"],
        ["صلاحيات"] = ["permission", "role"],
        ["مرور"] = ["password"],
        ["مستخدم"] = ["user"],
        ["مستخدمين"] = ["user"],
        ["خصم"] = ["discount"],
        ["فاتورة"] = ["invoice"],
        ["فواتير"] = ["invoice"],
        ["ضريبة"] = ["tax"],
        ["دفع"] = ["payment", "checkout"],
        ["طلب"] = ["order"],
        ["سلة"] = ["cart"],
        ["مخزون"] = ["inventory", "stock"],
        ["منتج"] = ["product"],
        ["بحث"] = ["search"],
        ["مشروع"] = ["project"],
        ["مهام"] = ["task"],
        ["مهمة"] = ["task"],
        ["محادثة"] = ["conversation", "chat"],
        ["قرارات"] = ["decision"],
        ["برومبت"] = ["prompt"],
        ["ذاكرة"] = ["memory"],
        ["تقارير"] = ["report"]
    };

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "for", "with", "from", "that", "this", "what", "where", "how", "why", "who",
        "are", "was", "were", "have", "has", "had", "does", "did", "can", "could", "should", "would",
        "about", "into", "your", "our", "all", "any", "not", "but", "you", "project", "file", "files",
        "code", "show", "tell", "give", "make", "need", "want", "please", "help",
        "شو", "وين", "كيف", "ليش", "على", "في", "من", "عن", "هذا", "هذه", "التي", "الذي", "هل", "ما", "مع", "إلى",
        "nedir", "nerede", "nasıl", "için", "ile", "bir", "bu", "şu", "ve", "veya", "proje", "dosya"
    };

    private string GetIndexDbPath(string rootPath)
    {
        var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath)).ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))[..16].ToLowerInvariant();
        return Path.Combine(indexRootDirectory, $"repo-{hash}.fts.db");
    }

    private static bool IsIndexablePath(string relativePath)
    {
        var file = Path.GetFileName(relativePath);
        if (file.Equals("package.json", StringComparison.OrdinalIgnoreCase) ||
            file.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase) ||
            file.Equals("docker-compose.yml", StringComparison.OrdinalIgnoreCase))
            return true;

        if (relativePath.Contains("license", StringComparison.OrdinalIgnoreCase) ||
            relativePath.Contains("/fonts/", StringComparison.OrdinalIgnoreCase) ||
            relativePath.Contains(".Designer.", StringComparison.OrdinalIgnoreCase) ||
            relativePath.Contains("ModelSnapshot", StringComparison.OrdinalIgnoreCase) ||
            relativePath.EndsWith(".min.js", StringComparison.OrdinalIgnoreCase) ||
            relativePath.EndsWith("package-lock.json", StringComparison.OrdinalIgnoreCase))
            return false;

        return IndexableExtensions.Contains(Path.GetExtension(relativePath));
    }

    private static int GetIndexPriority(string path)
    {
        var name = Path.GetFileName(path);
        if (name.Equals("README.md", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("schema.prisma", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("package.json", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("TASKS", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("architecture", StringComparison.OrdinalIgnoreCase))
            return 0;
        if (path.Contains("/api/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("Service", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("DbContext", StringComparison.OrdinalIgnoreCase))
            return 1;
        if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            return 2;
        return 3;
    }

    private static string ClassifyKind(string path)
    {
        if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) return "doc";
        if (path.EndsWith("schema.prisma", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".sql", StringComparison.OrdinalIgnoreCase) || path.Contains("DbContext", StringComparison.OrdinalIgnoreCase)) return "schema";
        if (path.Contains("/api/", StringComparison.OrdinalIgnoreCase) || path.Contains("Controller", StringComparison.OrdinalIgnoreCase) || path.Contains("route.", StringComparison.OrdinalIgnoreCase)) return "api";
        if (path.EndsWith("page.tsx", StringComparison.OrdinalIgnoreCase) || path.EndsWith("Form.cs", StringComparison.OrdinalIgnoreCase) || path.EndsWith("Dialog.cs", StringComparison.OrdinalIgnoreCase)) return "ui";
        if (path.Equals("package.json", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)) return "manifest";
        return "code";
    }

    private static IEnumerable<IndexChunk> SplitIntoChunks(string path, string kind, string content)
    {
        var lines = content.Split('\n');
        if (lines.Length == 0) yield break;

        var step = Math.Max(1, ChunkLineSize - ChunkLineOverlap);
        var lastHeadingOrSymbol = Path.GetFileName(path);
        for (var i = 0; i < lines.Length; i += step)
        {
            var end = Math.Min(lines.Length, i + ChunkLineSize);
            var sb = new StringBuilder();
            for (var j = i; j < end; j++)
            {
                var line = lines[j].TrimEnd('\r');
                sb.AppendLine(line);
                if (kind == "doc" && line.TrimStart().StartsWith('#'))
                    lastHeadingOrSymbol = line.Trim().TrimStart('#', ' ');
                else
                {
                    var sym = ChunkSymbolRegex().Match(line);
                    if (sym.Success) lastHeadingOrSymbol = sym.Groups["name"].Value;
                }
            }
            var text = sb.ToString().Trim();
            if (text.Length >= 12)
                yield return new IndexChunk(path, i + 1, end, kind, lastHeadingOrSymbol, text);
            if (end >= lines.Length) break;
        }
    }

    private static async Task<string> ReadBoundedTextAsync(string fullPath, CancellationToken cancellationToken)
    {
        using var reader = File.OpenText(fullPath);
        var buffer = new char[MaxFileChars];
        var count = await reader.ReadBlockAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
        return new string(buffer, 0, count);
    }

    private static async Task EnsureSchemaAsync(SqliteConnection conn, CancellationToken cancellationToken)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture) == 0)
        {
            // Only the disposable per-folder search cache needs rebuilding.
            cmd.CommandText = """
                BEGIN IMMEDIATE;
                DROP TABLE IF EXISTS repo_chunks;
                DROP TABLE IF EXISTS indexed_files;
                PRAGMA user_version = 1;
                COMMIT;
                """;
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        cmd.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS indexed_files (
                path TEXT PRIMARY KEY,
                mtime_ticks INTEGER NOT NULL
            );
            CREATE VIRTUAL TABLE IF NOT EXISTS repo_chunks USING fts5(
                path,
                symbol,
                content,
                start_line UNINDEXED,
                end_line UNINDEXED,
                kind UNINDEXED,
                identifier_words,
                tokenize='porter unicode61'
            );
            """;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task DeletePathAsync(SqliteConnection conn, SqliteTransaction tx, string path, CancellationToken cancellationToken)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM repo_chunks WHERE path = $p; DELETE FROM indexed_files WHERE path = $p;";
        cmd.Parameters.AddWithValue("$p", path);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])|_")]
    private static partial Regex IdentifierBoundary();

    private static async Task InsertChunkAsync(SqliteConnection conn, SqliteTransaction tx, IndexChunk chunk, CancellationToken cancellationToken)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO repo_chunks (path, symbol, content, start_line, end_line, kind, identifier_words)
            VALUES ($path, $symbol, $content, $start, $end, $kind, $words);
            """;
        cmd.Parameters.AddWithValue("$path", chunk.Path);
        cmd.Parameters.AddWithValue("$symbol", chunk.Symbol);
        cmd.Parameters.AddWithValue("$content", chunk.Content);
        cmd.Parameters.AddWithValue("$start", chunk.StartLine);
        cmd.Parameters.AddWithValue("$end", chunk.EndLine);
        cmd.Parameters.AddWithValue("$kind", chunk.Kind);
        var words = Regex.Matches(chunk.Content, @"[A-Za-z][A-Za-z0-9_]{3,80}")
            .Select(m => m.Value).Where(name => IdentifierBoundary().IsMatch(name))
            .Distinct(StringComparer.Ordinal).Take(128)
            .Select(name => IdentifierBoundary().Replace(name, " "));
        cmd.Parameters.AddWithValue("$words", string.Join(' ', words));
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task UpsertFileMetaAsync(SqliteConnection conn, SqliteTransaction tx, string path, long mtimeTicks, CancellationToken cancellationToken)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO indexed_files (path, mtime_ticks) VALUES ($p, $m)
            ON CONFLICT(path) DO UPDATE SET mtime_ticks = excluded.mtime_ticks;
            """;
        cmd.Parameters.AddWithValue("$p", path);
        cmd.Parameters.AddWithValue("$m", mtimeTicks);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed record IndexChunk(string Path, int StartLine, int EndLine, string Kind, string Symbol, string Content);
}
