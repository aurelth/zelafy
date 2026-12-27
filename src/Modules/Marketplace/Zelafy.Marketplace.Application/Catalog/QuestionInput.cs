using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Catalog;

/// <summary>Uma pergunta como a tela a manda: o tipo é o código de <see cref="QuestionView.Kind"/>; sem <paramref name="Id"/>, é nova.</summary>
public sealed record QuestionInput(Guid? Id, string? Text, string? Kind, bool Required, IReadOnlyList<string?>? Options);

/// <summary>Os códigos estáveis dos tipos de resposta.</summary>
internal static class QuestionKinds
{
    private static readonly IReadOnlyDictionary<string, QuestionKind> ByCode = new Dictionary<string, QuestionKind>
    {
        ["one"] = QuestionKind.One,
        ["many"] = QuestionKind.Many,
        ["number"] = QuestionKind.Number,
        ["text"] = QuestionKind.Text,
    };

    public static string CodeOf(QuestionKind kind) => ByCode.Single(pair => pair.Value == kind).Key;

    /// <summary>A lista que a tela mandou, conferida contra a que existe (ver <see cref="CatalogQuestion.BuildList"/>).</summary>
    public static Result<IReadOnlyList<CatalogQuestion>> BuildList(
        string? serviceCode,
        IReadOnlyList<QuestionInput?>? inputs,
        IEnumerable<CatalogQuestion> all)
    {
        var drafts = new List<QuestionDraft?>();
        foreach (var input in inputs ?? [])
        {
            if (input?.Kind is not { } code || !ByCode.TryGetValue(code, out var kind))
            {
                return MarketplaceErrors.InvalidQuestions;
            }

            drafts.Add(new QuestionDraft(input.Id, input.Text, kind, input.Required, input.Options));
        }

        return CatalogQuestion.BuildList(serviceCode, drafts, all.Where(question => question.ServiceCode == serviceCode));
    }
}
