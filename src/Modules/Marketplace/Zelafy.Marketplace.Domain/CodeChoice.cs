using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>Um código do catálogo (de serviço ou de cidade) e se ele está ligado, isto é, se aparece para as pessoas.</summary>
public sealed record CatalogOption(string Code, bool IsActive);

/// <summary>A escolha de códigos do catálogo (serviços, cidades): a regra é a mesma, só a lista e o erro mudam.</summary>
internal static class CodeChoice
{
    /// <summary>
    /// Os códigos com que o perfil fica, sem repetição e na ordem do catálogo. É preciso pedir ao menos um código ligado
    /// e nenhum que o catálogo não tenha. Os desligados não aparecem na tela, então a pessoa não tem como confirmá-los:
    /// os que ela já tinha (<paramref name="held"/>) continuam guardados, para valerem de novo quando a equipe os ligar,
    /// e um desligado que ela não tinha é deixado de lado. Só valem os códigos exatos, sem variação de caixa nem espaços.
    /// </summary>
    public static Result<IReadOnlyList<string>> From(
        IEnumerable<string?>? requested,
        IReadOnlyList<CatalogOption> options,
        IReadOnlyList<string> held,
        Error invalid)
    {
        if (requested is null)
        {
            return invalid;
        }

        var wanted = requested.ToHashSet();
        if (wanted.Any(code => options.All(option => option.Code != code))
            || !options.Any(option => option.IsActive && wanted.Contains(option.Code)))
        {
            return invalid;
        }

        return Result.Success<IReadOnlyList<string>>(
            [.. options.Where(option => option.IsActive ? wanted.Contains(option.Code) : held.Contains(option.Code)).Select(option => option.Code)]);
    }
}
