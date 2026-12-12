using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

public class SharedKernelRulesTests
{
    // O SharedKernel é a base de todos os módulos: não pode conhecer nenhuma tecnologia de infraestrutura.
    private static readonly string[] Infrastructure =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        "Hangfire",
        "StackExchange.Redis",
        "Amazon",
        "Serilog",
        "OpenTelemetry",
    ];

    [Fact]
    public void SharedKernel_DoesNotDependOnInfrastructure()
    {
        Types.InAssembly(typeof(Result).Assembly)
            .ShouldNot().HaveDependencyOnAny(Infrastructure)
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void Dispatchers_AreNotPublic()
    {
        var dispatchers = Types.InAssemblies(Architecture.Assemblies)
            .That().ImplementInterface(typeof(ICommandDispatcher))
            .Or().ImplementInterface(typeof(IQueryDispatcher));

        dispatchers.GetTypes().Should().HaveCount(2, "a regra não pode passar no vazio");
        dispatchers.Should().NotBePublic().GetResult().ShouldBeSatisfied();
    }
}
