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
        failure.Should().Contain("Log").And.Contain("Brevo");
    }

    [Fact]
    public void BothProblemsAtOnce_AreBothReported()
    {
        var result = Validate(new OtpInfrastructureOptions { HashKey = string.Empty, Sender = "Twilio" });

        result.Failures.Should().HaveCount(2);
    }

    private const string BrevoKey = "xkeysib-chave-ficticia-0123456789";

    private static OtpInfrastructureOptions WithBrevo(Action<Zelafy.Identity.Infrastructure.Delivery.BrevoSmsOptions>? configure = null)
    {
        var options = Valid(OtpInfrastructureOptions.BrevoSender);
        options.Brevo.ApiKey = BrevoKey;
        configure?.Invoke(options.Brevo);
        return options;
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void TheBrevoSender_WithAKey_IsAllowedInEveryEnvironment_Production_Included(string environment)
    {
        Validate(WithBrevo(), environment).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("Brevo")]
    [InlineData("brevo")]
    [InlineData("BREVO")]
    public void TheBrevoSender_IsRecognisedInAnyCase(string sender)
    {
        var options = WithBrevo();
        options.Sender = sender;

        Validate(options).Succeeded.Should().BeTrue();
        OtpInfrastructureOptionsValidator.IsBrevoSender(sender).Should().BeTrue();
        OtpInfrastructureOptionsValidator.IsLogSender(sender).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TheBrevoSender_WithoutTheKey_TheFailureTellsHowToSetIt(string key)
    {
        var result = Validate(WithBrevo(brevo => brevo.ApiKey = key));

        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity__Otp__Brevo__ApiKey");
    }

    [Theory]
    [InlineData("chave com espaco")]
    [InlineData("chave com espaço")]
    [InlineData("chave\ncom-quebra")]
    [InlineData("chave-com-acento-é")]
    [InlineData("chave\tcom-tab")]
    public void ABrevoKeyThatCannotGoInAnHttpHeader_IsRefusedWithoutEchoingIt(string key)
    {
        var result = Validate(WithBrevo(brevo => brevo.ApiKey = key));

        var failure = result.Failures.Should().ContainSingle().Subject;
        failure.Should().Contain("Identity:Otp:Brevo:ApiKey");
        failure.Should().NotContain(key);
    }

    [Fact]
    public void ABrevoKeyWithSurroundingSpaces_IsAccepted_BecauseItIsTrimmedWhereItIsUsed()
    {
        Validate(WithBrevo(brevo => brevo.ApiKey = $"  {BrevoKey}\r\n")).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Zelafy Brasil")]
    [InlineData("Zelafy123456")]
    [InlineData("NomeMuitoGrandeDemais")]
    [InlineData("Zélafy")]
    [InlineData("Zela-fy")]
    public void ABrevoSenderNameThatTheSmsCannotCarry_IsRefused(string name)
    {
        var result = Validate(WithBrevo(brevo => brevo.SenderName = name));

        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity:Otp:Brevo:SenderName");
    }

    [Theory]
    [InlineData("Zelafy")]
    [InlineData("Z")]
    [InlineData("ZelafyDev01")]
    public void ABrevoSenderName_OfOneToElevenLettersAndDigits_IsAccepted(string name)
    {
        Validate(WithBrevo(brevo => brevo.SenderName = name)).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    [InlineData(60_001)]
    [InlineData(-1)]
    public void ABrevoTimeoutOutsideOneAndSixtySeconds_IsRefused(int milliseconds)
    {
        var result = Validate(WithBrevo(brevo => brevo.Timeout = TimeSpan.FromMilliseconds(milliseconds)));

        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity:Otp:Brevo:Timeout");
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(10_000)]
    [InlineData(60_000)]
    public void ABrevoTimeoutBetweenOneAndSixtySeconds_IsAccepted(int milliseconds)
    {
        Validate(WithBrevo(brevo => brevo.Timeout = TimeSpan.FromMilliseconds(milliseconds))).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void EveryBrevoProblemIsReportedAtOnce()
    {
        var result = Validate(WithBrevo(brevo =>
        {
            brevo.ApiKey = string.Empty;
            brevo.SenderName = "Nome Invalido";
            brevo.Timeout = TimeSpan.Zero;
        }));

        result.Failures.Should().HaveCount(3);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Log")]
    public void TheBrevoSettings_AreNotChecked_WhenTheSenderIsNotBrevo(string sender)
    {
        var options = Valid(sender);
        options.Brevo.ApiKey = "chave inválida com espaço";
        options.Brevo.SenderName = "Nome Invalido";
        options.Brevo.Timeout = TimeSpan.Zero;

        Validate(options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void TheDefaults_OfTheBrevoSettings_AreTheOnesTheDocumentationPromises()
    {
        var brevo = new Zelafy.Identity.Infrastructure.Delivery.BrevoSmsOptions();

        brevo.SenderName.Should().Be("Zelafy");
        brevo.Timeout.Should().Be(TimeSpan.FromSeconds(10));
        brevo.ApiKey.Should().BeEmpty("a chave nunca tem valor padrão");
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
