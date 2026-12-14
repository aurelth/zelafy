using Zelafy.Api.Endpoints;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

public class ApiRulesTests
{
    private static readonly System.Reflection.Assembly Api = typeof(Program).Assembly;

    [Fact]
    public void Api_ExposesOnlyProgramPublicly()
    {
        // O Program é público porque o SDK web do .NET 10 o gera assim (PublicProgramSourceGenerator); todo o resto é interno.
        var types = Types.InAssembly(Api).That().DoNotHaveName("Program");

        types.GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");
        types.Should().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void EndpointModules_AreSealedAndNotPublic()
    {
        var modules = Types.InAssembly(Api).That().ImplementInterface(typeof(IEndpointModule));

        modules.GetTypes().Should().HaveCountGreaterThanOrEqualTo(2, "a regra não pode passar no vazio");
        modules.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void SharedKernel_DoesNotDependOnTheApi()
    {
        Types.InAssembly(typeof(Result).Assembly)
            .ShouldNot().HaveDependencyOn("Zelafy.Api")
            .GetResult()
            .ShouldBeSatisfied();
    }
}
