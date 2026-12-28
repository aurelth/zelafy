using System.Globalization;
using System.Text;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application.Notices;

/// <summary>
/// Os textos dos SMS. Todos em ASCII, curtos (um segmento só) e sem o motivo do ajuste: a mensagem aparece na
/// tela bloqueada, e o motivo a pessoa lê dentro do Zelafy. Mudar um texto é mudar o que chega ao celular de todo mundo.
/// </summary>
internal static class NoticeTexts
{
    public const string Approved = "Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.";

    public const string NeedsAdjustment = "Zelafy: precisamos de um ajuste nos seus documentos. Abra o Zelafy, veja o motivo e envie as fotos de novo.";

    /// <summary>O aviso a quem estava na lista de espera (aprovado em 2026-12-28). O painel mostra este mesmo texto antes de ligar a cidade.</summary>
    public static string CityOpened(string city) => $"Zelafy: chegamos a {Ascii(city)}! Abra zelafy.com para pedir seus orcamentos.";

    /// <summary>O texto de uma decisão sobre os documentos.</summary>
    public static string For(NoticeKind kind) => kind switch
    {
        NoticeKind.Approved => Approved,
        NoticeKind.NeedsAdjustment => NeedsAdjustment,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Aviso sem texto."),
    };

    /// <summary>O nome sem acento: um acento só já faz o SMS caber em 70 caracteres em vez de 160.</summary>
    private static string Ascii(string name)
        => string.Concat(name.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => c is >= ' ' and <= '~' ? c : ' '));
}
