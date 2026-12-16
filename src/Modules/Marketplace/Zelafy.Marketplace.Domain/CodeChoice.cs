using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>A escolha de códigos de uma lista fixa (serviços, cidades): a regra é a mesma, só a lista e o erro mudam.</summary>
internal static class CodeChoice
{
    /// <summary>
    /// Os códigos pedidos, sem repetição e na ordem da lista, ou o erro se vier vazio ou com um código que a lista não
    /// tem. Só valem os códigos exatos: o contrato com o front-end não aceita variação de caixa nem espaços.
    /// </summary>
    public static Result<IReadOnlyList<string>> From(IEnumerable<string?>? requested, IReadOnlyList<string> allowed, Error invalid)
    {
        if (requested is null)
        {
            return invalid;
        }

        var wanted = requested.ToList();
        if (wanted.Count == 0 || wanted.Any(code => code is null || !allowed.Contains(code)))
        {
            return invalid;
        }

        return Result.Success<IReadOnlyList<string>>([.. allowed.Where(code => wanted.Contains(code))]);
    }
}
