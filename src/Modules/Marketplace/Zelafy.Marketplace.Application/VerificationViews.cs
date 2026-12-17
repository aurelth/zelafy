using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application;

/// <summary>
/// A verificação como a própria pessoa a vê no Perfil e na tela de documentos. O <paramref name="Status"/> é um
/// código estável: <c>incomplete</c> (faltam documentos), <c>in-review</c> (em análise), <c>approved</c> (aprovado) ou
/// <c>needs-adjustment</c> (precisa de ajuste, com o motivo em <paramref name="Note"/>, vazio nos demais). Os
/// documentos são só os que já foram enviados; a tela sabe quais são os quatro.
/// </summary>
public sealed record VerificationView(string Status, string Note, IReadOnlyList<VerificationDocumentView> Documents);

/// <summary>Um documento enviado: o tipo (código), o nome e o tamanho que a tela mostra, e quando foi enviado.</summary>
public sealed record VerificationDocumentView(string Type, string FileName, long SizeBytes, DateTimeOffset UploadedAt);

/// <summary>Monta a <see cref="VerificationView"/>: um lugar só para a consulta, o salvar do perfil e os comandos da verificação mostrarem o mesmo.</summary>
internal static class VerificationViews
{
    public static VerificationView Of(ProfessionalProfile profile, IReadOnlyList<VerificationDocument> documents)
        => new(
            CodeOf(profile.Status),
            profile.ReviewNote,
            [.. documents
                .OrderBy(document => DocumentTypes.All.ToList().IndexOf(document.Type))
                .Select(document => new VerificationDocumentView(document.Type, document.FileName, document.SizeBytes, document.UploadedAt))]);

    internal static string CodeOf(VerificationStatus status) => status switch
    {
        VerificationStatus.Incomplete => "incomplete",
        VerificationStatus.InReview => "in-review",
        VerificationStatus.Approved => "approved",
        VerificationStatus.NeedsAdjustment => "needs-adjustment",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Estado da verificação sem código."),
    };

    /// <summary>
    /// O estado que o painel do Admin pede pelo código (<c>in-review</c>, <c>approved</c> ou <c>needs-adjustment</c>);
    /// sem código, os cadastros que esperam análise. O estado "faltam documentos" não é de quem confere: não existe aqui.
    /// </summary>
    internal static Result<VerificationStatus> ParseReviewStatus(string? code)
        => code switch
        {
            null or "" or "in-review" => VerificationStatus.InReview,
            "approved" => VerificationStatus.Approved,
            "needs-adjustment" => VerificationStatus.NeedsAdjustment,
            _ => Result.Failure<VerificationStatus>(MarketplaceErrors.InvalidVerificationStatus),
        };
}
