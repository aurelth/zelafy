using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// Os documentos que o profissional envia para ser verificado, por um código estável (o texto que a pessoa lê é do
/// front-end): a frente e o verso do documento com foto (RG ou CNH), a selfie segurando o documento e o comprovante
/// de residência. Os quatro são obrigatórios para mandar para análise.
/// </summary>
public static class DocumentTypes
{
    public const string IdFront = "id-front";

    public const string IdBack = "id-back";

    public const string Selfie = "selfie";

    public const string ProofOfAddress = "proof-of-address";

    /// <summary>Todos os documentos, na ordem em que a tela os mostra.</summary>
    public static IReadOnlyList<string> All { get; } = [IdFront, IdBack, Selfie, ProofOfAddress];

    /// <summary>O código pedido, se for exatamente o de um documento da lista (sem variação de caixa nem espaços), ou <see cref="MarketplaceErrors.InvalidDocumentType"/>.</summary>
    public static Result<string> Parse(string? code)
        => code is not null && All.Contains(code)
            ? Result.Success(code)
            : Result.Failure<string>(MarketplaceErrors.InvalidDocumentType);
}
