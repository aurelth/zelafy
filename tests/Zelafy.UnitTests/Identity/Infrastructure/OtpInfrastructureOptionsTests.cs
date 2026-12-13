using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class OtpInfrastructureOptionsTests
{
    private static OtpInfrastructureOptions Valid(string sender = "") => new() { HashKey = TestKeys.OtpHashKey, Sender = sender };

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(OtpInfrastructureOptions options, string environment = "Staging")
        => new OtpInfrastructureOptionsValidator(new FakeEnvironment(environment)).Validate(null, options);

    [Fact]
    public void AKeyAndNoSender_Passes()
    {
        Validate(Valid()).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void WithoutTheKey_TheFailureTellsHowToSetIt()
    {
        var result = Validate(new OtpInfrastructureOptions());

        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity__Otp__HashKey");
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("isto não é base64!!")]
    public void AnInvalidKey_IsRefusedWithoutEchoingIt(string key)
    {
        var result = Validate(new OtpInfrastructureOptions { HashKey = key });

        var failure = result.Failures.Should().ContainSingle().Subject;
        failure.Should().Contain("Identity:Otp:HashKey");
        failure.Should().NotContain(key);
    }

    [Fact]
    public void AKeyThatIsTooShort_IsRefusedWithoutEchoingItsText()
    {
        var shortKey = TestKeys.Base64(1, 31);

        var result = Validate(new OtpInfrastructureOptions { HashKey = shortKey });

        result.Failures.Should().ContainSingle().Which.Should().NotContain(shortKey);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public void TheLogSender_IsAllowedOutsideProduction(string environment)
    {
        Validate(Valid(OtpInfrastructureOptions.LogSender), environment).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("Log")]
    [InlineData("log")]
    [InlineData("LOG")]
    public void TheLogSender_IsRefusedInProduction_InAnyCase(string sender)
    {
        var result = Validate(Valid(sender), "Production");

        result.Failures.Should().ContainSingle().Which.Should().Contain("produção");
    }

    [Fact]
    public void NoSender_IsFineInProduction_ItJustFailsClosedWhenSending()
    {
        Validate(Valid(), "Production").Succeeded.Should().BeTrue();
    }

    [Fact]
    public void AnUnknownSender_IsRefusedAndTheAllowedValuesAreListed()
    {
        var result = Validate(Valid("Twilio"));

        var failure = result.Failures.Should().ContainSingle().Subject;
        failure.Should().Contain("Twilio");
        failure.Should().Contain("Log");
    }

    [Fact]
    public void BothProblemsAtOnce_AreBothReported()
    {
        var result = Validate(new OtpInfrastructureOptions { HashKey = string.Empty, Sender = "Twilio" });

        result.Failures.Should().HaveCount(2);
    }

    [Fact]
    public void KeyBytes_OfAnInvalidKey_Throws()
    {
        var act = () => new OtpInfrastructureOptions { HashKey = "curta" }.KeyBytes();

        act.Should().Throw<InvalidOperationException>();
    }

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Zelafy.Tests";

        public string ContentRootPath { get; set; } = string.Empty;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
