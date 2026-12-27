using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.Api.Hosting;

namespace Zelafy.UnitTests.Api.Hosting;

public class RateLimitingOptionsTests
{
    private static ServiceProvider Build(params (string Key, string Value)[] settings)
        => new ServiceCollection().AddZelafyRateLimiting(OptionsHarness.ConfigurationOf(settings)).BuildServiceProvider();

    private static RateLimitingOptions Resolve(params (string Key, string Value)[] settings)
    {
        using var provider = Build(settings);
        return provider.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
    }

    private static IReadOnlyList<string> FailuresOf(params (string Key, string Value)[] settings)
    {
        using var provider = Build(settings);
        return OptionsHarness.FailuresOf<RateLimitingOptions>(provider);
    }

    [Fact]
    public void TheDefaults_AreValid_AndStrictestWhereASmsIsSent()
    {
        var options = Resolve();

        options.AuthCode.PermitLimit.Should().Be(10);
        options.AuthCode.Window.Should().Be(TimeSpan.FromMinutes(15));
        options.AuthVerify.PermitLimit.Should().Be(30);
        options.AuthGeneral.PermitLimit.Should().Be(60);
        options.AuthGeneral.Window.Should().Be(TimeSpan.FromMinutes(1));
        options.AuthCode.PermitLimit.Should().BeLessThan(options.AuthVerify.PermitLimit);
        options.DocumentUpload.PermitLimit.Should().Be(30);
        options.DocumentUpload.Window.Should().Be(TimeSpan.FromMinutes(15));
        options.PostalCode.PermitLimit.Should().Be(30);
        options.PostalCode.Window.Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void EachRule_CanBeConfiguredOnItsOwn()
    {
        var options = Resolve(
            ("RateLimiting:AuthCode:PermitLimit", "3"),
            ("RateLimiting:AuthCode:Window", "01:00:00"),
            ("RateLimiting:AuthVerify:PermitLimit", "7"),
            ("RateLimiting:AuthGeneral:Window", "00:00:30"));

        options.AuthCode.PermitLimit.Should().Be(3);
        options.AuthCode.Window.Should().Be(TimeSpan.FromHours(1));
        options.AuthVerify.PermitLimit.Should().Be(7);
        options.AuthVerify.Window.Should().Be(TimeSpan.FromMinutes(15), "o que não foi configurado fica no padrão");
        options.AuthGeneral.Window.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Theory]
    [InlineData("1", "00:00:01")]
    [InlineData("100000", "1.00:00:00")]
    public void TheBounds_AreAccepted(string permitLimit, string window)
    {
        var act = () => Resolve(
            ("RateLimiting:AuthCode:PermitLimit", permitLimit),
            ("RateLimiting:AuthCode:Window", window));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("AuthCode")]
    [InlineData("AuthVerify")]
    [InlineData("AuthGeneral")]
    [InlineData("DocumentUpload")]
    [InlineData("PostalCode")]
    public void APermitLimitOutOfRange_FailsAndNamesTheRule(string rule)
    {
        var failures = FailuresOf(($"RateLimiting:{rule}:PermitLimit", "0"));

        failures.Should().ContainSingle().Which.Should().Contain($"RateLimiting:{rule}:PermitLimit");
    }

    [Fact]
    public void ATooLargePermitLimit_Fails()
    {
        var failures = FailuresOf(("RateLimiting:AuthCode:PermitLimit", "100001"));

        failures.Should().ContainSingle().Which.Should().Contain("RateLimiting:AuthCode:PermitLimit");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("1.00:00:01")]
    public void AWindowOutOfRange_FailsAndNamesTheRule(string window)
    {
        var failures = FailuresOf(("RateLimiting:AuthVerify:Window", window));

        failures.Should().ContainSingle().Which.Should().Contain("RateLimiting:AuthVerify:Window");
    }

    [Fact]
    public void EveryInvalidRule_IsReported_NotJustTheFirst()
    {
        var failures = FailuresOf(
            ("RateLimiting:AuthCode:PermitLimit", "0"),
            ("RateLimiting:AuthVerify:Window", "00:00:00"),
            ("RateLimiting:AuthGeneral:PermitLimit", "-5"));

        failures.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(10, "00:15:00", "00:01:30")]
    [InlineData(2, "01:00:00", "00:30:00")]
    [InlineData(60, "00:01:00", "00:00:01")]
    [InlineData(1, "00:00:30", "00:00:30")]
    public void TheBucketRefills_OneTokenEveryWindowDividedByTheLimit(int permitLimit, string window, string expected)
    {
        var rule = new RateLimitRule { PermitLimit = permitLimit, Window = TimeSpan.Parse(window, System.Globalization.CultureInfo.InvariantCulture) };

        RateLimitingExtensions.ReplenishmentPeriod(rule)
            .Should().Be(TimeSpan.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void TheBucketNeverRefillsFasterThanOneTokenPerMillisecond()
    {
        var rule = new RateLimitRule { PermitLimit = 100_000, Window = TimeSpan.FromSeconds(1) };

        RateLimitingExtensions.ReplenishmentPeriod(rule).Should().Be(TimeSpan.FromMilliseconds(1));
    }
}
