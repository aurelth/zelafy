using Zelafy.Persistence;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

public class PersistenceRulesTests
{
    private static readonly System.Reflection.Assembly Persistence = typeof(PersistenceServiceCollectionExtensions).Assembly;

    [Fact]
    public void Persistence_DoesNotDependOnTheApi()
    {
        Types.InAssembly(Persistence)
            .ShouldNot().HaveDependencyOn("Zelafy.Api")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void SharedKernel_DoesNotDependOnPersistence()
    {
        Types.InAssembly(typeof(Result).Assembly)
            .ShouldNot().HaveDependencyOn("Zelafy.Persistence")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void Persistence_ExposesOnlyItsRegistrationAndItsOptions()
    {
        // Todo o resto (a transação, a sonda, o log) é interno: o resto do sistema só conhece os contratos do SharedKernel.
        var publicTypes = Types.InAssembly(Persistence).That().ArePublic().GetTypes().Select(type => type.Name);

        publicTypes.Should().BeEquivalentTo(
            [nameof(PersistenceServiceCollectionExtensions), nameof(PostgresOptions)]);
    }

    [Fact]
    public void TheApi_TouchesPersistenceOnlyToRegisterIt()
    {
        var api = Types.InAssembly(typeof(Program).Assembly).That().DoNotHaveName("Program");

        api.GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");
        api.ShouldNot().HaveDependencyOn("Zelafy.Persistence").GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheApi_DoesNotTalkToTheDatabaseDriver()
    {
        Types.InAssembly(typeof(Program).Assembly)
            .ShouldNot().HaveDependencyOnAny("Npgsql", "Microsoft.EntityFrameworkCore")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void OnlyPersistence_ImplementsTheDatabaseContracts()
    {
        var implementations = Types.InAssemblies(Architecture.Assemblies)
            .That().ImplementInterface(typeof(IAtomicWork))
            .Or().ImplementInterface(typeof(IDbSession))
            .Or().ImplementInterface(typeof(IDatabaseProbe));

        implementations.GetTypes().Should().HaveCountGreaterThanOrEqualTo(2, "a regra não pode passar no vazio");
        implementations.Should().ResideInNamespace("Zelafy.Persistence").GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheDatabaseImplementations_AreSealedAndNotPublic()
    {
        var implementations = Types.InAssembly(Persistence)
            .That().ImplementInterface(typeof(IAtomicWork))
            .Or().ImplementInterface(typeof(IDatabaseProbe));

        implementations.GetTypes().Should().HaveCount(2, "a regra não pode passar no vazio");
        implementations.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }
}
