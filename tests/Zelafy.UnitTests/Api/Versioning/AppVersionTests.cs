using Microsoft.Extensions.Configuration;
using Zelafy.Api.Versioning;

namespace Zelafy.UnitTests.Api.Versioning;

public class AppVersionTests
{
    [Theory]
    [InlineData("sha-3f9c2d1", "1.2.3+deadbeef", "sha-3f9c2d1")]
    [InlineData(null, "1.2.3+deadbeef", "1.2.3")]
    [InlineData(null, "1.2.3", "1.2.3")]
    [InlineData("", "1.2.3", "1.2.3")]
    [InlineData("   ", null, "dev")]
    [InlineData(null, null, "dev")]
    [InlineData("has space", null, "dev")]
    [InlineData("line\nbreak", "2.0.0", "2.0.0")]
    public void Resolve_PicksTheFirstSafeValue(string? fromEnvironment, string? fromAssembly, string expected)
    {
        AppVersion.Resolve(fromEnvironment, fromAssembly).Should().Be(expected);
    }

    [Fact]
    public void Resolve_RejectsAValueLongerThan64Characters()
    {
        AppVersion.Resolve(new string('a', 65), "1.0.0").Should().Be("1.0.0");
        AppVersion.Resolve(new string('a', 64), "1.0.0").Should().HaveLength(64);
    }

    [Fact]
    public void Variable_IsTheNameTheDeployFills()
    {
        AppVersion.Variable.Should().Be("ZELAFY_VERSION");
    }

    [Fact]
    public void ResolveFrom_ReadsTheVariableFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [AppVersion.Variable] = "sha-abc1234" })
            .Build();

        AppVersion.ResolveFrom(configuration).Value.Should().Be("sha-abc1234");
    }

    [Fact]
    public void ResolveFrom_WithoutTheVariable_FallsBackToTheAssemblyVersion()
    {
        var configuration = new ConfigurationBuilder().Build();

        AppVersion.ResolveFrom(configuration).Value.Should().MatchRegex(@"^\d+\.\d+\.\d+");
    }
}
