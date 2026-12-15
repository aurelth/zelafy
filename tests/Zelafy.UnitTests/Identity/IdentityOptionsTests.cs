using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.CompleteProfile;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.UpdateProfile;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.UnitTests.Identity;

public class IdentityOptionsTests
{
    [Fact]
    public void TheDefaults_AreTheValuesOfTheApprovedLoginDesign()
    {
        var otp = new OtpOptions();

        otp.CodeLength.Should().Be(6);
        otp.CodeLifetime.Should().Be(TimeSpan.FromMinutes(5));
        otp.MaxAttempts.Should().Be(3);
        otp.ResendInterval.Should().Be(TimeSpan.FromSeconds(60));
        otp.MaxRequestsPerHour.Should().Be(3);
        otp.LockDuration.Should().Be(TimeSpan.FromMinutes(15));
        otp.MaxSmsPerHour.Should().Be(20);
        otp.MaxSmsPerDay.Should().Be(50);
        new SessionOptions().RefreshTokenLifetime.Should().Be(TimeSpan.FromDays(7));
        new OtpOptionsValidator().Validate(null, otp).Succeeded.Should().BeTrue();
        new SessionOptionsValidator().Validate(null, new SessionOptions()).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(nameof(OtpOptions.CodeLength), 3)]
    [InlineData(nameof(OtpOptions.CodeLength), 9)]
    [InlineData(nameof(OtpOptions.MaxAttempts), 0)]
    [InlineData(nameof(OtpOptions.MaxRequestsPerHour), 0)]
    [InlineData(nameof(OtpOptions.MaxSmsPerHour), 0)]
    [InlineData(nameof(OtpOptions.MaxSmsPerHour), -5)]
    public void ANumberOutOfRange_IsRefusedAndNamed(string property, int value)
    {
        var options = new OtpOptions();
        typeof(OtpOptions).GetProperty(property)!.SetValue(options, value);

        var result = new OtpOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain($"Identity:Otp:{property}");
    }

    [Theory]
    [InlineData(nameof(OtpOptions.CodeLifetime))]
    [InlineData(nameof(OtpOptions.ResendInterval))]
    [InlineData(nameof(OtpOptions.LockDuration))]
    public void ADurationThatIsNotPositive_IsRefusedAndNamed(string property)
    {
        var options = new OtpOptions();
        typeof(OtpOptions).GetProperty(property)!.SetValue(options, TimeSpan.Zero);

        var result = new OtpOptionsValidator().Validate(null, options);

        result.Failures.Should().ContainSingle().Which.Should().Contain($"Identity:Otp:{property}");
    }

    [Fact]
    public void ADailySmsCapBelowTheHourlyOne_IsRefusedAndNamed()
    {
        var options = new OtpOptions { MaxSmsPerHour = 10, MaxSmsPerDay = 9 };

        var result = new OtpOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity:Otp:MaxSmsPerDay");
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(1, 1)]
    [InlineData(10, 11)]
    [InlineData(100000, 100000)]
    public void ADailySmsCapThatFitsTheHourlyOne_IsAccepted(int perHour, int perDay)
    {
        var options = new OtpOptions { MaxSmsPerHour = perHour, MaxSmsPerDay = perDay };

        new OtpOptionsValidator().Validate(null, options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void ARefreshTokenLifetimeThatIsNotPositive_IsRefused()
    {
        var result = new SessionOptionsValidator().Validate(null, new SessionOptions { RefreshTokenLifetime = TimeSpan.Zero });

        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity:Session:RefreshTokenLifetime");
    }

    [Fact]
    public void TheConfiguration_IsBoundFromTheIdentitySection()
    {
        using var provider = Build(new()
        {
            ["Identity:Otp:MaxAttempts"] = "5",
            ["Identity:Otp:ResendInterval"] = "00:00:30",
            ["Identity:Otp:MaxSmsPerHour"] = "7",
            ["Identity:Otp:MaxSmsPerDay"] = "30",
            ["Identity:Session:RefreshTokenLifetime"] = "1.00:00:00",
        });

        var otp = provider.GetRequiredService<IOptions<OtpOptions>>().Value;

        otp.MaxAttempts.Should().Be(5);
        otp.ResendInterval.Should().Be(TimeSpan.FromSeconds(30));
        otp.MaxSmsPerHour.Should().Be(7);
        otp.MaxSmsPerDay.Should().Be(30);
        provider.GetRequiredService<IOptions<SessionOptions>>().Value.RefreshTokenLifetime.Should().Be(TimeSpan.FromDays(1));
    }

    [Fact]
    public void AnInvalidConfiguration_StopsTheStartup()
    {
        using var provider = Build(new() { ["Identity:Session:RefreshTokenLifetime"] = "00:00:00" });

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain("Identity:Session:RefreshTokenLifetime");
    }

    [Fact]
    public void AnInvalidOtpConfiguration_StopsTheStartupToo()
    {
        using var provider = Build(new() { ["Identity:Otp:MaxAttempts"] = "0" });

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain("Identity:Otp:MaxAttempts");
    }

    [Fact]
    public void AnInvalidConfiguration_IsReportedWhenTheOptionsAreUsed()
    {
        using var provider = Build(new() { ["Identity:Otp:MaxAttempts"] = "0" });

        var act = () => provider.GetRequiredService<IOptions<OtpOptions>>().Value;

        act.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain("Identity:Otp:MaxAttempts");
    }

    [Theory]
    [InlineData("rascunho-1")]
    [InlineData("2026-12.v1_a")]
    [InlineData("A")]
    public void ATermsVersionMadeOfSafeCharacters_IsAccepted(string version)
    {
        new TermsOptionsValidator().Validate(null, new TermsOptions { Version = version }).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("com espaço")]
    [InlineData("a b")]
    [InlineData("a\nb")]
    [InlineData("a\tb")]
    [InlineData("versão-1")]
    [InlineData("a/b")]
    [InlineData("a;b")]
    [InlineData("0123456789012345678901234567890123")]
    public void ATermsVersionThatIsEmptyLongOrHasOtherCharacters_IsRefusedAndNamed(string version)
    {
        var result = new TermsOptionsValidator().Validate(null, new TermsOptions { Version = version });

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("Identity:Terms:Version");
    }

    [Fact]
    public void ATermsVersionOfExactlyTheMaximumLength_IsAccepted()
    {
        var version = new string('a', TermsOptions.MaxVersionLength);

        new TermsOptionsValidator().Validate(null, new TermsOptions { Version = version }).Succeeded.Should().BeTrue();
        TermsOptions.MaxVersionLength.Should().Be(32);
    }

    [Fact]
    public void TheTermsVersion_IsBoundFromTheIdentitySection()
    {
        using var provider = Build(new() { ["Identity:Terms:Version"] = "v2026-12" });

        provider.GetRequiredService<IOptions<TermsOptions>>().Value.Version.Should().Be("v2026-12");
    }

    [Fact]
    public void WithoutATermsVersion_TheStartupFailsAndNamesTheSetting()
    {
        var services = new ServiceCollection();
        services.AddIdentityApplication(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain("Identity:Terms:Version");
    }

    [Fact]
    public void TheModule_RegistersItsHandlersAndValidatorsWithTheScopeLifetime()
    {
        var services = new ServiceCollection();
        services.AddIdentityApplication(new ConfigurationBuilder().Build());

        var registered = services.Select(descriptor => descriptor.ServiceType).ToHashSet();

        registered.Should().Contain(
        [
            typeof(ICommandHandler<RequestLoginCodeCommand, LoginCodeRequest>),
            typeof(ICommandHandler<VerifyLoginCodeCommand, LoginCodeVerification>),
            typeof(ICommandHandler<RefreshSessionCommand, SessionRefresh>),
            typeof(ICommandHandler<LogoutCommand>),
            typeof(ICommandHandler<CompleteProfileCommand, CompletedProfile>),
            typeof(FluentValidation.IValidator<CompleteProfileCommand>),
            typeof(ICommandHandler<UpdateProfileCommand, CurrentUser>),
            typeof(FluentValidation.IValidator<UpdateProfileCommand>),
            typeof(FluentValidation.IValidator<RequestLoginCodeCommand>),
            typeof(FluentValidation.IValidator<VerifyLoginCodeCommand>),
            typeof(FluentValidation.IValidator<RefreshSessionCommand>),
            typeof(FluentValidation.IValidator<LogoutCommand>),
        ]);
        services.Where(descriptor => descriptor.ServiceType == typeof(ICommandHandler<LogoutCommand>))
            .Should().ContainSingle().Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void TheRegistration_RefusesMissingArguments()
    {
        var withoutServices = () => IdentityApplicationExtensions.AddIdentityApplication(null!, new ConfigurationBuilder().Build());
        var withoutConfiguration = () => new ServiceCollection().AddIdentityApplication(null!);

        withoutServices.Should().Throw<ArgumentNullException>().WithParameterName("services");
        withoutConfiguration.Should().Throw<ArgumentNullException>().WithParameterName("configuration");
    }

    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        values.TryAdd("Identity:Terms:Version", "teste-1");

        var services = new ServiceCollection();
        services.AddIdentityApplication(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        return services.BuildServiceProvider();
    }
}
