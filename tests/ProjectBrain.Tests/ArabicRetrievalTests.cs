using ProjectBrain.Application.Folders;
using ProjectBrain.Infrastructure.Search;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ArabicRetrievalTests
{
    [Fact]
    public async Task ArabicTaskFindsEnglishDefinitionAndCallerWithRealCitations()
    {
        var root = Directory.CreateTempSubdirectory();
        var indexDir = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "Prices.cs"), "public decimal ApplyDiscount(decimal price) => price * 0.9m;");
            File.WriteAllText(Path.Combine(root.FullName, "Order.cs"), "decimal total = prices.ApplyDiscount(value);");
            File.WriteAllText(Path.Combine(root.FullName, "Other.cs"), "public class Other { }");
            var index = new LocalRepoSearchIndex(indexDir.FullName);
            await index.EnsureIndexedAsync(ProjectFolderScanner.Scan(root.FullName));
            var hits = await index.SearchAsync(root.FullName, "بدي أصلح مشكلة الخصم اللي بتنحسب مرتين بالفاتورة");
            Assert.Contains(hits, h => h.Citation == "Prices.cs:1-1" && h.Snippet.Contains("ApplyDiscount", StringComparison.Ordinal));
            Assert.Contains(hits, h => h.Citation == "Order.cs:1-1" && h.Snippet.Contains("ApplyDiscount", StringComparison.Ordinal));
            Assert.DoesNotContain(hits, h => h.RelativePath == "Other.cs");
        }
        finally
        {
            root.Delete(true);
            indexDir.Delete(true);
        }
    }
}
