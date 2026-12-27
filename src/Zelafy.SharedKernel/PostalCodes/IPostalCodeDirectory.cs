namespace Zelafy.SharedKernel.PostalCodes;

/// <summary>De um CEP para o endereço dele. Quem responde é um serviço de fora, com outro de reserva.</summary>
public interface IPostalCodeDirectory
{
    /// <summary>Procura o CEP. Nunca lança por falha de rede: ela vira <see cref="PostalCodeOutcome.Unavailable"/>.</summary>
    /// <param name="postalCode">Os 8 dígitos, sem hífen.</param>
    /// <param name="isUsable">
    /// Diz se dá para usar aquele endereço (por exemplo, se a cidade foi reconhecida). Um que não sirva é tratado como se
    /// o serviço não tivesse respondido, e o seguinte é consultado.
    /// </param>
    /// <param name="cancellationToken">O cancelamento de quem chamou, que é relançado.</param>
    Task<PostalCodeLookup> Find(string postalCode, Func<PostalCodeAddress, bool> isUsable, CancellationToken cancellationToken);
}

/// <summary>
/// O endereço de um CEP. Rua e bairro faltam no CEP único de uma cidade pequena; o código do IBGE falta quando o serviço
/// que respondeu não o informa.
/// </summary>
public sealed record PostalCodeAddress(string PostalCode, string? Street, string? Neighborhood, string City, string State, int? IbgeCode);

public enum PostalCodeOutcome
{
    Found,

    /// <summary>O CEP não existe.</summary>
    NotFound,

    /// <summary>Nenhum serviço soube responder agora.</summary>
    Unavailable,
}

/// <summary>A resposta da procura. Só <see cref="PostalCodeOutcome.Found"/> tem endereço.</summary>
public sealed record PostalCodeLookup
{
    public static readonly PostalCodeLookup NotFound = new(PostalCodeOutcome.NotFound, null);

    public static readonly PostalCodeLookup Unavailable = new(PostalCodeOutcome.Unavailable, null);

    private PostalCodeLookup(PostalCodeOutcome outcome, PostalCodeAddress? address)
    {
        Outcome = outcome;
        Address = address;
    }

    public PostalCodeOutcome Outcome { get; }

    public PostalCodeAddress? Address { get; }

    public static PostalCodeLookup Found(PostalCodeAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new PostalCodeLookup(PostalCodeOutcome.Found, address);
    }
}
