using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Application.Catalog;

/// <summary>
/// O catálogo como o painel do Admin o vê: tudo, ligado ou não. Todo comando do catálogo devolve esta mesma visão, já
/// com a mudança, para a tela nunca mostrar uma coisa e o banco guardar outra.
/// </summary>
public sealed record AdminCatalogView(
    IReadOnlyList<AdminCategoryView> Categories,
    IReadOnlyList<QuestionView> CommonQuestions,
    IReadOnlyList<AdminCityView> Cities);

/// <summary>Uma categoria, com os serviços dela. <paramref name="Professionals"/> é quantos profissionais fazem algum deles.</summary>
public sealed record AdminCategoryView(
    string Code,
    string Name,
    string Description,
    string Icon,
    bool Active,
    int Professionals,
    IReadOnlyList<AdminServiceView> Services);

public sealed record AdminServiceView(string Code, string Name, bool Active, IReadOnlyList<QuestionView> Questions);

/// <summary>Uma pergunta. O <paramref name="Kind"/> é um código estável: <c>one</c>, <c>many</c>, <c>number</c> ou <c>text</c>.</summary>
public sealed record QuestionView(Guid Id, string Text, string Kind, bool Required, IReadOnlyList<string> Options)
{
    internal static QuestionView Of(CatalogQuestion question)
        => new(question.Id, question.Text, QuestionKinds.CodeOf(question.Kind), question.IsRequired, question.Options);
}

/// <summary>
/// Uma cidade. <paramref name="Waiting"/> é quantas pessoas estão na lista de espera dela, e <paramref name="OpeningText"/>, o
/// SMS que elas recebem quando ela for ligada.
/// </summary>
public sealed record AdminCityView(string Code, string Name, string State, bool Active, int Professionals, int Waiting, string OpeningText);

/// <summary>Monta a <see cref="AdminCatalogView"/> a partir do banco: um lugar só para a consulta e para todos os comandos.</summary>
internal static class AdminCatalogViews
{
    public static async Task<AdminCatalogView> LoadAdminView(this ICatalogRepository repository, CancellationToken cancellationToken)
    {
        var catalog = await repository.LoadServices(cancellationToken);
        var questions = (await repository.LoadQuestions(cancellationToken)).ToLookup(question => question.ServiceCode);
        var cities = await repository.LoadCities(cancellationToken);
        var usage = await repository.CountUsage(cancellationToken);

        return new AdminCatalogView(
            [.. catalog.Categories.Select(category => new AdminCategoryView(
                category.Code,
                category.Name,
                category.Description,
                category.Icon,
                category.IsActive,
                usage.Categories.GetValueOrDefault(category.Code),
                [.. catalog.ServicesOf(category).Select(service => new AdminServiceView(
                    service.Code, service.Name, service.IsActive, [.. questions[service.Code].Select(QuestionView.Of)]))]))],
            [.. questions[null].Select(QuestionView.Of)],
            [.. cities.Select(city => new AdminCityView(
                city.Code, city.Name, city.State, city.IsActive, usage.Cities.GetValueOrDefault(city.Code),
                usage.Waiting.GetValueOrDefault(city.IbgeCode), NoticeTexts.CityOpened(city.Name)))]);
    }
}
