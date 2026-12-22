using ProjectBrain.Application.Folders;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class FirstScanTests
{
    [Fact]
    public void Scan_WithOnlyCode_SurfacesOpenWorkAndKeepsBlockersSeparate()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "Cart.cs"),
                "class Cart {\n// TODO: validate quantities\n// FIXME: prevent duplicate orders\nvoid Save() => throw new NotImplementedException();\n}");
            var scan = ProjectFolderScanner.Scan(root.FullName);
            Assert.Contains(scan.NextSteps, item => item.Source == "Cart.cs:2" && item.Text.Contains("validate quantities", StringComparison.Ordinal));
            Assert.Contains(scan.NextSteps, item => item.Source == "Cart.cs:4");
            Assert.DoesNotContain(scan.NextSteps, item => item.Source == "Cart.cs:3");
            Assert.Equal("Cart.cs:3", Assert.Single(scan.BlockedItems).Source);
            Assert.Empty(scan.CompletedItems);
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void Scan_WithoutTaskMarkers_OffersVerificationOfAnObservedSymbol()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "pricing.py"), "def calculate_total(items):\n    return sum(items)");
            var scan = ProjectFolderScanner.Scan(root.FullName);
            var proposal = Assert.Single(scan.NextSteps);
            Assert.Equal("pricing.py", proposal.Source);
            Assert.Contains("calculate_total", proposal.Text, StringComparison.Ordinal);
            Assert.Empty(scan.CompletedItems);
        }
        finally { root.Delete(true); }
    }
}
