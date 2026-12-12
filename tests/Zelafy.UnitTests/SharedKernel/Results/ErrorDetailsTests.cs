using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Results;

public class ErrorDetailsTests
{
    private static readonly ErrorDetail NameRequired = new("Name", "name.required", "O nome é obrigatório.");
    private static readonly ErrorDetail EmailInvalid = new("Email", "email.invalid", "O e-mail é inválido.");

    [Fact]
    public void Validation_WithDetails_ExposesThemInOrder()
    {
        var error = Error.Validation("validation.failed", "Dados inválidos.", [NameRequired, EmailInvalid]);

        error.Details.Should().Equal(NameRequired, EmailInvalid);
        error.Type.Should().Be(ErrorType.Validation);
        error.Code.Should().Be("validation.failed");
        error.Description.Should().Be("Dados inválidos.");
    }

    [Fact]
    public void Validation_WithoutDetails_HasAnEmptyList()
    {
        var error = Error.Validation("validation.failed", "Dados inválidos.");

        error.Details.Should().BeEmpty();
    }

    [Fact]
    public void Validation_WithNullDetails_Throws()
    {
        var act = () => Error.Validation("validation.failed", "Dados inválidos.", null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Validation_WithDetails_StillRequiresACodeAndADescription()
    {
        var blankCode = () => Error.Validation(" ", "Dados inválidos.", [NameRequired]);
        var blankDescription = () => Error.Validation("validation.failed", "", [NameRequired]);

        blankCode.Should().Throw<ArgumentException>();
        blankDescription.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Validation_KeepsACopyOfTheDetails()
    {
        // Quem criou a lista não pode alterar um erro que já circula.
        var details = new List<ErrorDetail> { NameRequired };
        var error = Error.Validation("validation.failed", "Dados inválidos.", details);

        details.Add(EmailInvalid);

        error.Details.Should().Equal(NameRequired);
    }

    [Fact]
    public void ErrorsWithoutDetails_HaveAnEmptyList()
    {
        Error.None.Details.Should().BeEmpty();
        Error.Failure("thing.failed", "The thing failed.").Details.Should().BeEmpty();
        Error.NotFound("thing.not_found", "The thing was not found.").Details.Should().BeEmpty();
    }

    [Fact]
    public void Errors_WithTheSameDetailsInDifferentLists_AreEqual()
    {
        var first = Error.Validation("validation.failed", "Dados inválidos.", [NameRequired, EmailInvalid]);
        var second = Error.Validation("validation.failed", "Dados inválidos.", new List<ErrorDetail> { NameRequired, EmailInvalid });

        first.Should().Be(second);
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Fact]
    public void Errors_WithDifferentDetails_AreNotEqual()
    {
        var withName = Error.Validation("validation.failed", "Dados inválidos.", [NameRequired]);
        var withEmail = Error.Validation("validation.failed", "Dados inválidos.", [EmailInvalid]);
        var withNone = Error.Validation("validation.failed", "Dados inválidos.");

        withName.Should().NotBe(withEmail);
        withName.Should().NotBe(withNone);
    }

    [Fact]
    public void Errors_WithTheSameDetailsInAnotherOrder_AreNotEqual()
    {
        var first = Error.Validation("validation.failed", "Dados inválidos.", [NameRequired, EmailInvalid]);
        var second = Error.Validation("validation.failed", "Dados inválidos.", [EmailInvalid, NameRequired]);

        first.Should().NotBe(second);
    }

    [Fact]
    public void ErrorDetail_CarriesOnlyTheFieldTheCodeAndTheMessage()
    {
        // Nunca o valor que o usuário digitou: o erro vai para o log e para a resposta da API.
        typeof(ErrorDetail).GetProperties().Select(property => property.Name)
            .Should().BeEquivalentTo(["Field", "Code", "Message"]);
    }
}
