using ProjectBrain.Application.Folders;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class WorkspaceChangesTests
{
    [Fact]
    public void ComparesLocalFilesAcrossScansWithoutSavingContents()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var repo = root.CreateSubdirectory("repo").FullName;
            var id = Guid.NewGuid();
            string Compare(Guid project) => WorkspaceChanges.CompareAndSave(ProjectFolderScanner.Scan(repo), root.FullName, project);
            var code = Path.Combine(repo, "Cart.cs");
            var old = Path.Combine(repo, "old.txt");
            File.WriteAllText(code, "private text A");
            var stamp = File.GetLastWriteTimeUtc(code);
            File.WriteAllText(old, "old");
            Assert.Empty(Compare(id));
            File.WriteAllText(code, "private text B");
            File.SetLastWriteTimeUtc(code, stamp);
            File.Delete(old);
            File.WriteAllText(Path.Combine(repo, "new.cs"), "new");
            Assert.Empty(Compare(Guid.NewGuid()));
            var result = Compare(id);
            Assert.Contains("Modified: Cart.cs", result, StringComparison.Ordinal);
            Assert.Contains("Added: new.cs", result, StringComparison.Ordinal);
            Assert.Contains("Removed: old.txt", result, StringComparison.Ordinal);
            Assert.Empty(Compare(id));
            foreach (var file in root.GetFiles())
                Assert.DoesNotContain("private text", File.ReadAllText(file.FullName), StringComparison.Ordinal);
        }
        finally { root.Delete(true); }
    }
}
