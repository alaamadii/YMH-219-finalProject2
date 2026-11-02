using ProjectBrain.Domain;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectIdentityTests
{
    [Fact]
    public void ProductName_IsNotEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(ProjectIdentity.Name));
    }

    [Fact]
    public void TurkishTitle_DescribesDeveloperOnboarding()
    {
        Assert.Contains("Geliştirici Oryantasyon", ProjectIdentity.TurkishTitle);
    }
}
