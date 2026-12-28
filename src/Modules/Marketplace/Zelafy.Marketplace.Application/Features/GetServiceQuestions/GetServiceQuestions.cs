using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.GetServiceQuestions;

/// <summary>
/// O que o pedido de um serviço pergunta. É público: a pessoa preenche antes de entrar. Sem o <paramref name="Service"/>
/// (nada escolhido ainda), só as perguntas que todo serviço faz.
/// </summary>
public sealed record GetServiceQuestionsQuery(string? Service) : IQuery<ServiceQuestionsView>;

/// <summary>As perguntas do próprio serviço e as que todo serviço faz, cada lista na ordem do painel.</summary>
public sealed record ServiceQuestionsView(IReadOnlyList<QuestionView> Own, IReadOnlyList<QuestionView> Common);

internal sealed class GetServiceQuestionsHandler(ICatalogRepository repository) : IQueryHandler<GetServiceQuestionsQuery, ServiceQuestionsView>
{
    public async Task<Result<ServiceQuestionsView>> Handle(GetServiceQuestionsQuery query, CancellationToken cancellationToken)
    {
        if (query.Service is not null && (await repository.LoadServices(cancellationToken)).FindOffered(query.Service) is null)
        {
            return MarketplaceErrors.ServiceNotFound;
        }

        var questions = (await repository.LoadQuestions(cancellationToken)).ToLookup(question => question.ServiceCode);
        var own = query.Service is null ? [] : questions[query.Service];
        return new ServiceQuestionsView([.. own.Select(QuestionView.Of)], [.. questions[null].Select(QuestionView.Of)]);
    }
}
