using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application.Notices;

/// <summary>
/// Os textos dos SMS. Todos em ASCII, curtos (um segmento só), sem link e sem o motivo do ajuste: a mensagem aparece na
/// tela bloqueada, e o motivo a pessoa lê dentro do Zelafy. Mudar um texto é mudar o que chega ao celular de todo mundo.
/// </summary>
internal static class VerificationNoticeTexts
{
    public const string Approved = "Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.";

    public const string NeedsAdjustment = "Zelafy: precisamos de um ajuste nos seus documentos. Abra o Zelafy, veja o motivo e envie as fotos de novo.";

    public static string For(VerificationNoticeKind kind) => kind switch
    {
        VerificationNoticeKind.Approved => Approved,
        VerificationNoticeKind.NeedsAdjustment => NeedsAdjustment,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Aviso sem texto."),
    };
}
