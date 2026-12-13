using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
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
        new SessionOptions().RefreshTokenLifetime.Should().Be(TimeSpan.FromDays(7));
        new OtpOptionsValidator().Validate(null, otp).Succeeded.Should().BeTrue();
        new SessionOptionsValidator().Validate(null, new SessionOptions()).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(nameof(OtpOptions.CodeLength), 3)]
    [InlineData(nameof(OtpOptions.CodeLength), 9)]
    [InlineData(nameof(OtpOptions.MaxAttempts), 0)]
    [InlineData(nameof(OtpOptions.MaxRequestsPerHour), 0)]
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
            ["Identity:Session:RefreshTokenLifetime"] = "1.00:00:00",
        });

        var otp = provider.GetRequiredService<IOptions<OtpOptions>>().Value;

        otp.MaxAttempts.Should().Be(5);
        otp.ResendInterval.Should().Be(TimeSpan.FromSeconds(30));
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
        var services = new ServiceCollection();
        services.AddIdentityApplication(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        return services.BuildServiceProvider();
    }
}
