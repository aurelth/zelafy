using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.Api.Hosting;

namespace Zelafy.UnitTests.Api.Hosting;

public class ForwardedHeadersSettingsTests
{
    private static ServiceProvider Build(params (string Key, string Value)[] settings)
        => new ServiceCollection().AddZelafyForwardedHeaders(OptionsHarness.ConfigurationOf(settings)).BuildServiceProvider();

    private static IReadOnlyList<string> FailuresOf(params (string Key, string Value)[] settings)
    {
        using var provider = Build(settings);
        return OptionsHarness.FailuresOf<ForwardedHeadersSettings>(provider);
    }

    [Fact]
    public void WithoutConfiguration_TheApiTrustsNoProxyButTheLoopback()
    {
        using var provider = Build();

        var options = provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        options.ForwardedHeaders.Should().Be(ForwardedHeaders.XForwardedFor);
        options.ForwardLimit.Should().Be(1);
        options.KnownIPNetworks.Should().ContainSingle("só o loopback vem por padrão");
    }

    [Fact]
    public void TheConfiguredLimitAndNetworks_ReachTheFrameworkOptions()
    {
        using var provider = Build(
            ("Http:ForwardedHeaders:ForwardLimit", "2"),
            ("Http:ForwardedHeaders:TrustedNetworks:0", "172.16.0.0/12"),
            ("Http:ForwardedHeaders:TrustedNetworks:1", "10.0.0.0/8"));

        var options = provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        options.ForwardLimit.Should().Be(2);
        options.KnownIPNetworks.Select(network => network.ToString())
            .Should().Contain(["172.16.0.0/12", "10.0.0.0/8"]);
    }

    [Fact]
    public void OnlyTheClientAddress_IsTakenFromTheForwardedHeaders()
    {
        using var provider = Build(("Http:ForwardedHeaders:ForwardLimit", "2"));

        var options = provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedProto).Should().BeFalse();
        options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedHost).Should().BeFalse();
    }

    [Theory]
    [InlineData("1")]
    [InlineData("5")]
    public void TheForwardLimitBounds_AreAccepted(string limit)
    {
        using var provider = Build(("Http:ForwardedHeaders:ForwardLimit", limit));

        var act = () => provider.GetRequiredService<IOptions<ForwardedHeadersSettings>>().Value;

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("6")]
    public void AForwardLimitOutOfRange_FailsAndNamesTheKey(string limit)
    {
        var failures = FailuresOf(("Http:ForwardedHeaders:ForwardLimit", limit));

        failures.Should().ContainSingle().Which.Should().Contain("Http:ForwardedHeaders:ForwardLimit");
    }

    [Theory]
    [InlineData("não é uma rede")]
    [InlineData("172.16.0.0")]
    [InlineData("10.0.0.0/33")]
    public void ANetworkThatIsNotCidr_FailsAndNamesItsPosition(string network)
    {
        var failures = FailuresOf(("Http:ForwardedHeaders:TrustedNetworks:0", network));

        failures.Should().ContainSingle().Which.Should().Contain("Http:ForwardedHeaders:TrustedNetworks:0");
    }

    [Theory]
    [InlineData("0.0.0.0/0")]
    [InlineData("::/0")]
    public void TheWholeInternet_IsNeverTrusted(string network)
    {
        var failures = FailuresOf(("Http:ForwardedHeaders:TrustedNetworks:0", network));

        failures.Should().ContainSingle().Which.Should().Contain("/0");
    }

    [Fact]
    public void EveryInvalidNetwork_IsReported_NotJustTheFirst()
    {
        var failures = FailuresOf(
            ("Http:ForwardedHeaders:ForwardLimit", "9"),
            ("Http:ForwardedHeaders:TrustedNetworks:0", "lixo"),
            ("Http:ForwardedHeaders:TrustedNetworks:1", "10.0.0.0/8"),
            ("Http:ForwardedHeaders:TrustedNetworks:2", "0.0.0.0/0"));

        failures.Should().HaveCount(3);
    }

    [Fact]
    public void AFailureMessage_NeverRepeatsTheValueThatWasTyped()
    {
        var failures = FailuresOf(("Http:ForwardedHeaders:TrustedNetworks:0", "segredo-digitado-por-engano"));

        failures.Should().OnlyContain(message => !message.Contains("segredo-digitado-por-engano"));
    }
}
