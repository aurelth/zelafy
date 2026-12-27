using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>Como o cliente responde: uma opção, várias, um número ou um texto curto.</summary>
public enum QuestionKind
{
    One,
    Many,
    Number,
    Text,
}

/// <summary>
/// Uma pergunta do pedido: de um serviço só (<see cref="ServiceCode"/>) ou de todos (sem serviço). As que todo pedido
/// faz sempre (onde, descrição, fotos e quando) não moram aqui: são fixas, porque o pedido depende delas para funcionar.
/// </summary>
public sealed class CatalogQuestion
{
    public const int MinTextLength = 3;

    public const int MaxTextLength = 120;

    public const int MaxOptionLength = 40;

    public const int MinOptions = 2;

    public const int MaxOptions = 12;

    /// <summary>Quantas perguntas cabem em um serviço, e quantas na lista de todos: mais que isso cansa quem pede.</summary>
    public const int MaxQuestions = 10;

    private readonly List<string> _options;

    private CatalogQuestion(
        Guid id,
        string? serviceCode,
        int position,
        string text,
        QuestionKind kind,
        bool isRequired,
        IReadOnlyList<string> options)
    {
        Id = id;
        ServiceCode = serviceCode;
        Position = position;
        Text = text;
        Kind = kind;
        IsRequired = isRequired;
        _options = [.. options];
    }

    /// <summary>Não muda quando a pergunta é editada: é por ele que uma resposta diz a que pergunta responde.</summary>
    public Guid Id { get; }

    /// <summary>O serviço dono da pergunta; nulo se ela é de todos.</summary>
    public string? ServiceCode { get; }

    /// <summary>O lugar na lista, a partir de 1.</summary>
    public int Position { get; }

    public string Text { get; }

    public QuestionKind Kind { get; }

    public bool IsRequired { get; }

    /// <summary>As opções, na ordem; vazia quando a resposta é um número ou um texto.</summary>
    public IReadOnlyList<string> Options => _options.AsReadOnly();

    /// <summary>
    /// A lista de perguntas como passa a ser: a ordem é a do pedido, uma pergunta que já existia
    /// (<paramref name="current"/>) mantém o id, e uma nova, ou com um id que não é desta lista, ganha outro. Se uma só
    /// não servir, a lista inteira é recusada (<see cref="MarketplaceErrors.InvalidQuestions"/>).
    /// </summary>
    public static Result<IReadOnlyList<CatalogQuestion>> BuildList(
        string? serviceCode,
        IReadOnlyList<QuestionDraft?> drafts,
        IEnumerable<CatalogQuestion> current)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(current);

        if (drafts.Count > MaxQuestions)
        {
            return MarketplaceErrors.InvalidQuestions;
        }

        var known = current.Select(question => question.Id).ToHashSet();
        var built = new List<CatalogQuestion>();
        foreach (var draft in drafts)
        {
            if (draft is null
                || PlainText.NormalizeLine(draft.Text, MinTextLength, MaxTextLength) is not { } text
                || OptionsOf(draft) is not { } options)
            {
                return MarketplaceErrors.InvalidQuestions;
            }

            // "Remove" devolve verdadeiro uma vez só: o mesmo id repetido na lista não vira duas perguntas iguais.
            var id = draft.Id is { } given && known.Remove(given) ? given : Guid.CreateVersion7();
            built.Add(new CatalogQuestion(id, serviceCode, built.Count + 1, text, draft.Kind, draft.IsRequired, options));
        }

        return built;
    }

    // As opções conferidas; nulo se não servem. Fora das perguntas de escolha não há opções, e as que vierem são ignoradas.
    private static List<string>? OptionsOf(QuestionDraft draft)
    {
        if (draft.Kind is QuestionKind.Number or QuestionKind.Text)
        {
            return [];
        }

        var options = (draft.Options ?? []).Select(option => PlainText.NormalizeLine(option, 1, MaxOptionLength)).OfType<string>().ToList();
        var complete = options.Count == (draft.Options?.Count ?? 0) && options.Count is >= MinOptions and <= MaxOptions;

        return complete && options.Distinct(StringComparer.OrdinalIgnoreCase).Count() == options.Count ? options : null;
    }
}

/// <summary>Uma pergunta como o Admin a escreveu, ainda por conferir. Sem <paramref name="Id"/>, é nova.</summary>
public sealed record QuestionDraft(Guid? Id, string? Text, QuestionKind Kind, bool IsRequired, IReadOnlyList<string?>? Options);
