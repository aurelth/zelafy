using FluentValidation;
using Zelafy.Identity.Application;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

public class IdentityRulesTests
{
    private static readonly System.Reflection.Assembly Domain = typeof(User).Assembly;
    private static readonly System.Reflection.Assembly Application = typeof(IdentityApplicationExtensions).Assembly;

    [Fact]
    public void TheDomain_KnowsOnlyTheSharedKernel()
    {
        // O domínio não conhece a aplicação, o banco, a API nem biblioteca de infraestrutura (nem a de validação).
        Types.InAssembly(Domain).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");

        Types.InAssembly(Domain)
            .ShouldNot().HaveDependencyOnAny(
                "Zelafy.Identity.Application",
                "Zelafy.Identity.Infrastructure",
                "Zelafy.Persistence",
                "Zelafy.Api",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.Extensions",
                "Npgsql",
                "FluentValidation")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheApplication_DoesNotKnowTheOuterLayers()
    {
        Types.InAssembly(Application).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");

        Types.InAssembly(Application)
            .ShouldNot().HaveDependencyOnAny(
                "Zelafy.Identity.Infrastructure",
                "Zelafy.Persistence",
                "Zelafy.Api",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "Npgsql")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheApplication_NeverOpensTransactionsByItself()
    {
        // A transação é do pipeline: o handler só devolve o resultado, e o comportamento decide confirmar ou desfazer.
        Types.InAssembly(Application)
            .ShouldNot().HaveDependencyOnAny(typeof(IAtomicWork).FullName!, typeof(IDbSession).FullName!)
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheSharedKernelAndPersistence_DoNotKnowIdentity()
    {
        Types.InAssembly(typeof(Result).Assembly)
            .ShouldNot().HaveDependencyOn("Zelafy.Identity")
            .GetResult()
            .ShouldBeSatisfied();
        Types.InAssembly(typeof(Zelafy.Persistence.PersistenceServiceCollectionExtensions).Assembly)
            .ShouldNot().HaveDependencyOn("Zelafy.Identity")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheHandlers_AreSealedAndNotPublic()
    {
        var handlers = Types.InAssembly(Application)
            .That().ImplementInterface(typeof(ICommandHandler<>))
            .Or().ImplementInterface(typeof(ICommandHandler<,>));

        handlers.GetTypes().Should().HaveCount(4, "a regra não pode passar no vazio");
        handlers.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheValidators_AreSealedAndNotPublic()
    {
        var validators = Types.InAssembly(Application).That().Inherit(typeof(AbstractValidator<>));

        validators.GetTypes().Should().HaveCount(4, "a regra não pode passar no vazio");
        validators.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheCommands_ArePublicAndSealed()
    {
        // O contrato que a API vai despachar é público; o resto da aplicação é interno.
        var commands = Types.InAssembly(Application).That().ImplementInterface(typeof(IBaseCommand));

        commands.GetTypes().Should().HaveCount(4, "a regra não pode passar no vazio");
        commands.Should().BePublic().And().BeSealed().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void EveryCommandOfTheModule_HasExactlyOneHandler()
    {
        var commands = Types.InAssembly(Application).That().ImplementInterface(typeof(IBaseCommand)).GetTypes().ToList();
        var handlers = Types.InAssembly(Application)
            .That().ImplementInterface(typeof(ICommandHandler<>))
            .Or().ImplementInterface(typeof(ICommandHandler<,>))
            .GetTypes()
            .SelectMany(handler => handler.GetInterfaces())
            .Where(contract => contract.IsGenericType
                && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                    || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)))
            .Select(contract => contract.GetGenericArguments()[0])
            .ToList();

        handlers.Should().BeEquivalentTo(commands);
    }
}
