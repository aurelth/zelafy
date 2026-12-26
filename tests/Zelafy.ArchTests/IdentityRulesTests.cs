using FluentValidation;
using Zelafy.Identity.Application;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

public class IdentityRulesTests
{
    private static readonly System.Reflection.Assembly Domain = typeof(User).Assembly;
    private static readonly System.Reflection.Assembly Application = typeof(IdentityApplicationExtensions).Assembly;
    private static readonly System.Reflection.Assembly Infrastructure = typeof(IdentityModuleExtensions).Assembly;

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
                "System.Net.Http",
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
                "System.Net.Http",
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

        handlers.GetTypes().Should().HaveCount(11, "a regra não pode passar no vazio");
        handlers.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheValidators_AreSealedAndNotPublic()
    {
        var validators = Types.InAssembly(Application).That().Inherit(typeof(AbstractValidator<>));

        validators.GetTypes().Should().HaveCount(8, "tirar a foto, tirar a de outra pessoa e a limpeza não têm o que validar");
        validators.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheCommands_ArePublicAndSealed()
    {
        // O contrato que a API vai despachar é público; o resto da aplicação é interno.
        var commands = Types.InAssembly(Application).That().ImplementInterface(typeof(IBaseCommand));

        commands.GetTypes().Should().HaveCount(11, "a regra não pode passar no vazio");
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

    [Fact]
    public void TheQueryHandlers_AreSealedAndNotPublic()
    {
        var handlers = Types.InAssembly(Application).That().ImplementInterface(typeof(IQueryHandler<,>));

        handlers.GetTypes().Should().HaveCount(2, "a própria pessoa e a foto de perfil");
        handlers.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheInfrastructure_DoesNotKnowTheApiNorTheWebFramework()
    {
        Types.InAssembly(Infrastructure).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");

        Types.InAssembly(Infrastructure)
            .ShouldNot().HaveDependencyOnAny("Zelafy.Api", "Zelafy.Persistence", "Microsoft.AspNetCore", "Serilog")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void OnlyTheDeliveryNamespace_TalksHttp()
    {
        // O que fala com um provedor de SMS fica em Delivery: o resto da infraestrutura (banco, tokens) não abre conexão
        // HTTP. O registro do módulo só configura o cliente (endereço e prazo), por isso fica de fora.
        var httpUsers = Types.InAssembly(Infrastructure).That()
            .HaveDependencyOn("System.Net.Http")
            .And().DoNotHaveName(nameof(IdentityModuleExtensions));

        httpUsers.GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio: o remetente do Brevo usa HTTP");
        httpUsers.Should().ResideInNamespace("Zelafy.Identity.Infrastructure.Delivery").GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheInfrastructure_ExposesOnlyTheModuleRegistration()
    {
        // Repositórios, contexto de dados, segurança e remetentes são internos: a API só os registra, nunca os usa.
        // As migrations geradas pelo EF são públicas por convenção da ferramenta; ficam de fora da regra.
        var types = Types.InAssembly(Infrastructure)
            .That().DoNotHaveName(nameof(IdentityModuleExtensions))
            .And().DoNotResideInNamespaceStartingWith("Zelafy.Identity.Infrastructure.Data.Migrations");

        types.GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");
        types.Should().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheApi_TouchesTheInfrastructureOnlyToRegisterIt()
    {
        var dependents = Types.InAssembly(typeof(Program).Assembly)
            .That().HaveDependencyOn("Zelafy.Identity.Infrastructure")
            .GetTypes()
            .Select(type => type.Name)
            .ToList();

        dependents.Should().NotBeEmpty("a regra não pode passar no vazio");
        dependents.Should().OnlyContain(name => name == "Program", "só a partida liga o módulo; endpoints falam com a aplicação");
    }

    [Fact]
    public void TheEndpoints_NeverUseTheDomainEntities()
    {
        // Um endpoint fala com comandos e consultas, nunca com User, LoginChallenge nem UserSession.
        Types.InAssembly(typeof(Program).Assembly)
            .That().ResideInNamespaceStartingWith("Zelafy.Api.Endpoints")
            .ShouldNot().HaveDependencyOnAny("Zelafy.Identity.Domain.User", "Zelafy.Identity.Domain.LoginChallenge", "Zelafy.Identity.Domain.UserSession")
            .GetResult()
            .ShouldBeSatisfied();
    }
}
