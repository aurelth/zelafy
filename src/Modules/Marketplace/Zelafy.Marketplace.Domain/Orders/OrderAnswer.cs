using System.Globalization;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Domain.Orders;

/// <summary>
/// A resposta a uma pergunta do catálogo, com o texto da pergunta como a pessoa a leu: mudar ou apagar a pergunta no painel
/// não muda um pedido já feito. <paramref name="Common"/> diz se ela é das que todo serviço faz.
/// </summary>
public sealed record OrderAnswer(string Question, IReadOnlyList<string> Values, bool Common)
{
    public const int MaxNumber = 99_999;

    public const int MaxTextLength = 100;

    /// <summary>
    /// As respostas conferidas contra as perguntas que valem agora, na ordem delas, ou nulo se falta uma obrigatória ou
    /// alguma não serve. Uma opcional sem resposta fica de fora; a resposta a uma pergunta que não está na lista é ignorada
    /// (o Admin pode tê-la tirado enquanto a pessoa escrevia).
    /// </summary>
    public static IReadOnlyList<OrderAnswer>? Check(IEnumerable<CatalogQuestion> questions, IReadOnlyDictionary<Guid, IReadOnlyList<string>> given)
    {
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(given);

        var answers = new List<OrderAnswer>();
        foreach (var question in questions)
        {
            var values = given.GetValueOrDefault(question.Id) ?? [];
            if (values.Count == 0 || values.All(string.IsNullOrWhiteSpace))
            {
                if (question.IsRequired)
                {
                    return null;
                }

                continue;
            }

            if (ValuesFor(question, values) is not { } valid)
            {
                return null;
            }

            answers.Add(new OrderAnswer(question.Text, valid, question.ServiceCode is null));
        }

        return answers;
    }

    private static IReadOnlyList<string>? ValuesFor(CatalogQuestion question, IReadOnlyList<string> values) => question.Kind switch
    {
        QuestionKind.One => values.Count == 1 && question.Options.Contains(values[0]) ? [values[0]] : null,

        // Na ordem das opções, sem repetir, seja qual for a ordem em que a pessoa marcou.
        QuestionKind.Many => values.All(question.Options.Contains) ? [.. question.Options.Where(values.Contains)] : null,
        QuestionKind.Number => values.Count == 1
            && int.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number is >= 1 and <= MaxNumber
                ? [number.ToString(CultureInfo.InvariantCulture)]
                : null,
        QuestionKind.Text => values.Count == 1 && PlainText.NormalizeLine(values[0], 1, MaxTextLength) is { } text ? [text] : null,
        _ => null,
    };
}
