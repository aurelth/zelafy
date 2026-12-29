using FluentValidation;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

/// <summary>As mesmas regras de camadas do Identity, para o Marketplace, mais as que mantêm um módulo longe do outro.</summary>
public class MarketplaceRulesTests
{
    private static readonly System.Reflection.Assembly Domain = typeof(ProfessionalProfile).Assembly;
    private static readonly System.Reflection.Assembly Application = typeof(MarketplaceApplicationExtensions).Assembly;
    private static readonly System.Reflection.Assembly Infrastructure = typeof(MarketplaceModuleExtensions).Assembly;
    private static readonly System.Reflection.Assembly IdentityApplication = typeof(IUserRoleGrants).Assembly;

    [Fact]
    public void TheDomain_KnowsOnlyTheSharedKernel()
    {
        Types.InAssembly(Domain).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");

        Types.InAssembly(Domain)
            .ShouldNot().HaveDependencyOnAny(
                "Zelafy.Marketplace.Application",
                "Zelafy.Marketplace.Infrastructure",
                "Zelafy.Identity",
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
                "Zelafy.Marketplace.Infrastructure",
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
        Types.InAssembly(Application)
            .ShouldNot().HaveDependencyOnAny(typeof(IAtomicWork).FullName!, typeof(IDbSession).FullName!)
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheApplication_TalksToTheIdentityOnlyThroughItsContracts()
    {
        // O que o Marketplace usa do Identity é o que está em Contracts (o pedido de papel) e mais nada: nem o usuário,
        // nem os repositórios, nem os comandos, nem o banco.
        // Os tipos que o compilador cria (como o da lista somente leitura de uma expressão de coleção) existem com o mesmo
        // nome em cada assembly e não são do Identity: ficam de fora.
        var outsideTheContracts = IdentityApplication.GetTypes()
            .Where(type => type.Namespace is not (null or "Zelafy.Identity.Application.Contracts"))
            .Where(type => !Attribute.IsDefined(type, typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Select(type => type.FullName!)
            .ToArray();
        outsideTheContracts.Should().NotBeEmpty("a regra não pode passar no vazio");

        Types.InAssembly(Application)
            .ShouldNot().HaveDependencyOnAny(outsideTheContracts)
            .GetResult()
            .ShouldBeSatisfied();
        Types.InAssembly(Application)
            .ShouldNot().HaveDependencyOnAny("Zelafy.Identity.Domain", "Zelafy.Identity.Infrastructure")
            .GetResult()
            .ShouldBeSatisfied();

        Types.InAssembly(Application)
            .That().HaveDependencyOn(typeof(IUserRoleGrants).FullName!)
            .GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio: o salvar do perfil pede o papel por aqui");
    }

    [Fact]
    public void TheInfrastructure_DoesNotKnowTheIdentity()
    {
        // Os módulos só se ligam pela aplicação (Contracts): o banco de um não sabe do outro.
        Types.InAssembly(Infrastructure).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");

        Types.InAssembly(Infrastructure)
            .ShouldNot().HaveDependencyOn("Zelafy.Identity")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheIdentity_DoesNotKnowTheMarketplace()
    {
        foreach (var assembly in new[]
                 {
                     typeof(Zelafy.Identity.Domain.User).Assembly,
                     IdentityApplication,
                     typeof(Zelafy.Identity.Infrastructure.IdentityModuleExtensions).Assembly,
                 })
        {
            Types.InAssembly(assembly).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");

            Types.InAssembly(assembly)
                .ShouldNot().HaveDependencyOn("Zelafy.Marketplace")
                .GetResult()
                .ShouldBeSatisfied();
        }
    }

    [Fact]
    public void TheSharedKernelAndPersistence_DoNotKnowTheMarketplace()
    {
        Types.InAssembly(typeof(Result).Assembly)
            .ShouldNot().HaveDependencyOn("Zelafy.Marketplace")
            .GetResult()
            .ShouldBeSatisfied();
        Types.InAssembly(typeof(Zelafy.Persistence.PersistenceServiceCollectionExtensions).Assembly)
            .ShouldNot().HaveDependencyOn("Zelafy.Marketplace")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheHandlers_AreSealedAndNotPublic()
    {
        var handlers = Types.InAssembly(Application)
            .That().ImplementInterface(typeof(ICommandHandler<>))
            .Or().ImplementInterface(typeof(ICommandHandler<,>));

        handlers.GetTypes().Should().HaveCount(28, "salvar o perfil, enviar, tirar e mandar para análise os documentos, a limpeza dos arquivos, aprovar ou pedir ajuste, os dez do catálogo, entrar na lista de espera, enviar e cancelar um pedido, enviar e retirar uma proposta, e gravar, cobrar, simular, conferir e desfazer (dos dois lados) uma contratação");
        handlers.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheValidators_AreSealedAndNotPublic()
    {
        var validators = Types.InAssembly(Application).That().Inherit(typeof(AbstractValidator<>));

        validators.GetTypes().Should().HaveCount(3, "o perfil, o envio e a remoção de documento; mandar para análise, a limpeza e as decisões do Admin não têm o que validar (o motivo do ajuste é conferido pelo domínio)");
        validators.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheCommands_ArePublicAndSealed()
    {
        var commands = Types.InAssembly(Application).That().ImplementInterface(typeof(IBaseCommand));

        commands.GetTypes().Should().HaveCount(28, "a regra não pode passar no vazio");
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

        handlers.GetTypes().Should().HaveCount(24, "o perfil, a fila e o cadastro do Admin, a foto de um documento, os dois catálogos, a procura de municípios, o endereço de um CEP, a lista de espera, as perguntas de um serviço, a lista, o pedido e a foto do cliente, os quatro do painel do profissional, os três das propostas que o cliente compara, a conferência antes de pagar, e os três dos serviços contratados");
        handlers.Should().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheInfrastructure_DoesNotKnowTheApiNorTheWebFramework()
    {
        Types.InAssembly(Infrastructure)
            .ShouldNot().HaveDependencyOnAny("Zelafy.Api", "Zelafy.Persistence", "Microsoft.AspNetCore", "Serilog", "System.Net.Http")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheInfrastructure_ExposesOnlyTheModuleRegistration()
    {
        // Repositório, contexto de dados e migrator são internos: a API só os registra, nunca os usa. As migrations
        // geradas pelo EF são públicas por convenção da ferramenta; ficam de fora da regra.
        var types = Types.InAssembly(Infrastructure)
            .That().DoNotHaveName(nameof(MarketplaceModuleExtensions))
            .And().DoNotResideInNamespaceStartingWith("Zelafy.Marketplace.Infrastructure.Data.Migrations");

        types.GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");
        types.Should().NotBePublic().GetResult().ShouldBeSatisfied();
    }

    [Fact]
    public void TheApi_TouchesTheInfrastructureOnlyToRegisterIt()
    {
        var dependents = Types.InAssembly(typeof(Program).Assembly)
            .That().HaveDependencyOn("Zelafy.Marketplace.Infrastructure")
            .GetTypes()
            .Select(type => type.Name)
            .ToList();

        dependents.Should().NotBeEmpty("a regra não pode passar no vazio");
        dependents.Should().OnlyContain(name => name == "Program", "só a partida liga o módulo; endpoints falam com a aplicação");
    }

    [Fact]
    public void TheEndpoints_NeverUseTheDomainEntities()
    {
        Types.InAssembly(typeof(Program).Assembly)
            .That().ResideInNamespaceStartingWith("Zelafy.Api.Endpoints")
            .ShouldNot().HaveDependencyOn("Zelafy.Marketplace.Domain")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void TheEndpointsOfTheMarketplace_NeverTouchTheIdentityApplicationInternals()
    {
        // O endpoint do Marketplace fala com comandos e consultas do Marketplace; do Identity, nada.
        var endpoints = Types.InAssembly(typeof(Program).Assembly)
            .That().ResideInNamespace("Zelafy.Api.Endpoints.Marketplace");

        endpoints.GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");
        endpoints.ShouldNot().HaveDependencyOnAny("Zelafy.Identity.Domain", "Zelafy.Identity.Application.Features", "Zelafy.Identity.Application.Abstractions")
            .GetResult()
            .ShouldBeSatisfied();
    }
}
