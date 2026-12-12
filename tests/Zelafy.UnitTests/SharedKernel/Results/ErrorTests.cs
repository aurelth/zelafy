using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Results;

public class ErrorTests
{
    public static TheoryData<string, ErrorType> FactoriesByType => new()
    {
        { nameof(Error.Failure), ErrorType.Failure },
        { nameof(Error.Validation), ErrorType.Validation },
        { nameof(Error.NotFound), ErrorType.NotFound },
        { nameof(Error.Conflict), ErrorType.Conflict },
        { nameof(Error.Unauthorized), ErrorType.Unauthorized },
        { nameof(Error.Forbidden), ErrorType.Forbidden },
    };

    [Theory]
    [MemberData(nameof(FactoriesByType))]
    public void Factory_SetsCodeDescriptionAndType(string factoryName, ErrorType expectedType)
    {
        var error = Create(factoryName, "thing.code", "Something happened.");

        error.Code.Should().Be("thing.code");
        error.Description.Should().Be("Something happened.");
        error.Type.Should().Be(expectedType);
    }

    [Theory]
    [MemberData(nameof(FactoriesByType))]
    public void Factory_WithBlankCode_Throws(string factoryName, ErrorType _)
    {
        var act = () => Create(factoryName, "  ", "Something happened.");

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [MemberData(nameof(FactoriesByType))]
    public void Factory_WithBlankDescription_Throws(string factoryName, ErrorType _)
    {
        var act = () => Create(factoryName, "thing.code", "");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void None_HasNoCodeAndNoDescription()
    {
        Error.None.Code.Should().BeEmpty();
        Error.None.Description.Should().BeEmpty();
    }

    // As fábricas têm a mesma assinatura; chamá-las pelo nome evita repetir o teste seis vezes.
    private static Error Create(string factoryName, string code, string description)
    {
        var factory = typeof(Error).GetMethod(factoryName, [typeof(string), typeof(string)])!;
        try
        {
            return (Error)factory.Invoke(null, [code, description])!;
        }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}
