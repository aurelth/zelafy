using System.Text.Json.Serialization;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.Marketplace.Application.Features.GetAdminCatalog;
using Zelafy.Marketplace.Application.Features.ManageCategories;
using Zelafy.Marketplace.Application.Features.ManageCities;
using Zelafy.Marketplace.Application.Features.ManageServices;
using Zelafy.Marketplace.Application.Features.SaveCommonQuestions;
using Zelafy.Marketplace.Application.Features.SearchMunicipalities;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Admin;

/// <summary>
/// "Serviços e cidades" no painel do Admin: categorias, serviços com as suas perguntas, as perguntas de todos e as
/// cidades. Toda mudança devolve o catálogo inteiro como ficou. Não há rota de apagar, de propósito: tudo só desliga. O
/// grupo herda de <see cref="AdminGroups"/> o papel de Admin e o "sem cache".
/// </summary>
internal sealed class AdminCatalogEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var catalog = AdminGroups.Create(endpoints, "/catalog");

        catalog.MapGet("/", Get);

        catalog.MapPost("/categories", (CategoryBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new CreateCategoryCommand(body.Name, body.Description, body.Icon), cancellationToken));
        catalog.MapPut("/categories/{code}", (string code, CategoryBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new UpdateCategoryCommand(code, body.Name, body.Description, body.Icon), cancellationToken));
        catalog.MapPut("/categories/{code}/position", (string code, PositionBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new MoveCategoryCommand(code, body.Position), cancellationToken));
        catalog.MapPut("/categories/{code}/active", (string code, ActiveBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new SetCategoryActiveCommand(code, body.Active), cancellationToken));

        catalog.MapPost("/categories/{code}/services", (string code, ServiceBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new CreateServiceCommand(code, body.Name, body.Questions), cancellationToken));
        catalog.MapPut("/services/{code}", (string code, ServiceBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new UpdateServiceCommand(code, body.Name, body.Questions), cancellationToken));
        catalog.MapPut("/services/{code}/active", (string code, ActiveBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new SetServiceActiveCommand(code, body.Active), cancellationToken));

        catalog.MapPut("/questions", (QuestionsBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new SaveCommonQuestionsCommand(body.Questions), cancellationToken));

        catalog.MapGet("/municipalities", SearchMunicipalities);
        catalog.MapPost("/cities", (CityBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new AddCityCommand(body.IbgeCode), cancellationToken));
        catalog.MapPut("/cities/{code}/active", (string code, ActiveBody body, ICommandDispatcher commands, CancellationToken cancellationToken)
            => Change(commands, new SetCityActiveCommand(code, body.Active), cancellationToken));
    }

    private static async Task<IResult> Get(IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new GetAdminCatalogQuery(), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> SearchMunicipalities(string? search, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new SearchMunicipalitiesQuery(search), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Change(ICommandDispatcher commands, ICommand<AdminCatalogView> command, CancellationToken cancellationToken)
    {
        var result = await commands.Dispatch(command, cancellationToken);
        return result.ToHttpResult();
    }

    internal sealed record CategoryBody(string? Name, string? Description, string? Icon);

    internal sealed record PositionBody(int Position);

    // Sem o campo, o pedido é recusado: um corpo vazio nunca desliga nada.
    internal sealed record ActiveBody([property: JsonRequired] bool Active);

    internal sealed record ServiceBody(string? Name, QuestionInput?[]? Questions);

    internal sealed record QuestionsBody(QuestionInput?[]? Questions);

    internal sealed record CityBody(int IbgeCode);
}
