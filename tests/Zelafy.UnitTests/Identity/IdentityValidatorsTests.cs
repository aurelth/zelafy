using FluentValidation.Results;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.CompleteProfile;
using Zelafy.Identity.Application.Features.DirectLogin;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.UpdateProfile;
using Zelafy.Identity.Application.Features.VerifyLoginCode;

namespace Zelafy.UnitTests.Identity;

public class IdentityValidatorsTests
{
    private static ValidationFailure Single(FluentValidation.Results.ValidationResult result)
        => result.Errors.Should().ContainSingle().Subject;

    [Theory]
    [InlineData("(47) 99123-4567")]
    [InlineData("+55 47 99123-4567")]
    public void RequestingACode_AcceptsAMobileNumber(string phone)
    {
        new RequestLoginCodeValidator().Validate(new RequestLoginCodeCommand(phone)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("(47) 3312-3456")]
    public void RequestingACode_RefusesAnythingElseWithAStableCode(string phone)
    {
        var failure = Single(new RequestLoginCodeValidator().Validate(new RequestLoginCodeCommand(phone)));

        failure.PropertyName.Should().Be("Phone");
        failure.ErrorCode.Should().Be("identity.phone.invalid");
        failure.ErrorMessage.Should().Be("Informe um celular válido, com DDD.");
    }

    [Fact]
    public void EnteringWithoutTheCode_AsksForTheSameValidPhone()
    {
        new DirectLoginValidator().Validate(new DirectLoginCommand(IdentityWorld.Phone)).IsValid.Should().BeTrue();

        var failure = Single(new DirectLoginValidator().Validate(new DirectLoginCommand("123")));
        failure.ErrorCode.Should().Be("identity.phone.invalid");
        failure.ErrorMessage.Should().Be("Informe um celular válido, com DDD.");
    }

    [Fact]
    public void Confirming_AcceptsAValidPhoneAndACodeOfTheRightLength()
    {
        var validator = new VerifyLoginCodeValidator(Options.Create(new OtpOptions()));

        validator.Validate(new VerifyLoginCodeCommand(IdentityWorld.Phone, "123456")).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    [InlineData("12 456")]
    public void Confirming_RefusesACodeThatIsNotSixDigits(string code)
    {
        var validator = new VerifyLoginCodeValidator(Options.Create(new OtpOptions()));

        var failure = Single(validator.Validate(new VerifyLoginCodeCommand(IdentityWorld.Phone, code)));

        failure.PropertyName.Should().Be("Code");
        failure.ErrorCode.Should().Be("identity.code.invalid");
        failure.ErrorMessage.Should().Be("O código tem 6 números.");
    }

    [Fact]
    public void Confirming_FollowsTheConfiguredCodeLength()
    {
        var validator = new VerifyLoginCodeValidator(Options.Create(new OtpOptions { CodeLength = 4 }));

        validator.Validate(new VerifyLoginCodeCommand(IdentityWorld.Phone, "1234")).IsValid.Should().BeTrue();
        validator.Validate(new VerifyLoginCodeCommand(IdentityWorld.Phone, "123456")).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Confirming_RefusesAnInvalidPhone()
    {
        var validator = new VerifyLoginCodeValidator(Options.Create(new OtpOptions()));

        var failure = Single(validator.Validate(new VerifyLoginCodeCommand("123", "123456")));

        failure.PropertyName.Should().Be("Phone");
        failure.ErrorCode.Should().Be("identity.phone.invalid");
    }

    [Fact]
    public void RefreshAndLogout_NeedATokenOfReasonableSize()
    {
        var refresh = new RefreshSessionValidator();
        var logout = new LogoutValidator();
        var tooLong = new string('a', 513);

        refresh.Validate(new RefreshSessionCommand("token")).IsValid.Should().BeTrue();
        refresh.Validate(new RefreshSessionCommand(string.Empty)).IsValid.Should().BeFalse();
        refresh.Validate(new RefreshSessionCommand(tooLong)).IsValid.Should().BeFalse();
        logout.Validate(new LogoutCommand("token")).IsValid.Should().BeTrue();
        logout.Validate(new LogoutCommand(string.Empty)).IsValid.Should().BeFalse();
        logout.Validate(new LogoutCommand(tooLong)).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("Maria Souza", "client")]
    [InlineData("José", "professional")]
    [InlineData("  Ana   Clara ", "client")]
    public void CompletingTheProfile_AcceptsANameAndARole(string name, string role)
    {
        new CompleteProfileValidator().Validate(new CompleteProfileCommand(Guid.NewGuid(), name, role, true)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Ana1")]
    [InlineData("<b>")]
    public void CompletingTheProfile_RefusesAnInvalidNameWithAStableCode(string name)
    {
        var failure = Single(new CompleteProfileValidator().Validate(new CompleteProfileCommand(Guid.NewGuid(), name, "client", true)));

        failure.PropertyName.Should().Be("Name");
        failure.ErrorCode.Should().Be("identity.name.invalid");
        failure.ErrorMessage.Should().Be("Informe seu nome, com pelo menos 2 letras.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Client")]
    [InlineData("admin")]
    public void CompletingTheProfile_RefusesAnInvalidRoleWithAStableCode(string role)
    {
        var failure = Single(new CompleteProfileValidator().Validate(new CompleteProfileCommand(Guid.NewGuid(), "Maria Souza", role, true)));

        failure.PropertyName.Should().Be("Role");
        failure.ErrorCode.Should().Be("identity.role.invalid");
        failure.ErrorMessage.Should().Be("Escolha como você quer começar.");
    }

    [Theory]
    [InlineData("Maria Souza")]
    [InlineData("José d'Ávila-Neto Jr.")]
    [InlineData("  Ana   Clara ")]
    public void UpdatingTheProfile_AcceptsAName(string name)
    {
        new UpdateProfileValidator().Validate(new UpdateProfileCommand(Guid.NewGuid(), name)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("Ana1")]
    [InlineData("<b>")]
    public void UpdatingTheProfile_RefusesAnInvalidNameWithTheSameCodeAsTheSignUp(string name)
    {
        var failure = Single(new UpdateProfileValidator().Validate(new UpdateProfileCommand(Guid.NewGuid(), name)));

        failure.PropertyName.Should().Be("Name");
        failure.ErrorCode.Should().Be("identity.name.invalid");
        failure.ErrorMessage.Should().Be("Informe seu nome, com pelo menos 2 letras.");
    }

    [Fact]
    public void CompletingTheProfile_RefusesWithoutTheAcceptedTermsWithAStableCode()
    {
        var failure = Single(new CompleteProfileValidator().Validate(new CompleteProfileCommand(Guid.NewGuid(), "Maria Souza", "client", false)));

        failure.PropertyName.Should().Be("AcceptedTerms");
        failure.ErrorCode.Should().Be("identity.terms.not_accepted");
        failure.ErrorMessage.Should().Be("Para continuar, aceite os Termos de Uso e a Política de Privacidade.");
    }

    [Fact]
    public void CompletingTheProfile_ReportsEveryFieldThatIsWrong()
    {
        var result = new CompleteProfileValidator().Validate(new CompleteProfileCommand(Guid.NewGuid(), "", "", false));

        result.Errors.Select(failure => failure.PropertyName).Should().BeEquivalentTo("Name", "Role", "AcceptedTerms");
    }
}
