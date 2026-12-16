using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O motivo que a equipe escreve ao pedir um ajuste nos documentos ("a foto da frente ficou desfocada"): obrigatório,
/// até 300 caracteres, só texto, guardado normalizado como o "Sobre você". A pessoa o lê no Perfil.
/// </summary>
public static class ReviewNotes
{
    public const int MaxLength = 300;

    public static Result<string> Normalize(string? input)
        => PlainText.Normalize(input, MaxLength) is { Length: > 0 } value
            ? Result.Success(value)
            : Result.Failure<string>(MarketplaceErrors.InvalidReviewNote);
}
