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
    /// <summary>O que cabe num SMS só.</summary>
    internal const int MaxLength = 160;

    public const string Approved = "Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.";

    public const string NeedsAdjustment = "Zelafy: precisamos de um ajuste nos seus documentos. Abra o Zelafy, veja o motivo e envie as fotos de novo.";

    /// <summary>O aviso a quem estava na lista de espera (aprovado em 2026-12-28). O painel mostra este mesmo texto antes de ligar a cidade.</summary>
    public static string CityOpened(string city) => $"Zelafy: chegamos a {Ascii(city)}! Abra zelafy.com para pedir seus orcamentos.";

    /// <summary>
    /// O aviso ao profissional (aprovado em 2026-12-28). Os nomes vêm do catálogo e podem ser longos: o que não cabe num SMS
    /// sai, primeiro o serviço, depois a categoria.
    /// </summary>
    public static string NewOrder(string city, string category, string service)
    {
        string[] texts =
        [
            NewOrder($" em {city}: {category}, {service}"),
            NewOrder($" em {city}: {category}"),
            NewOrder($" em {city}"),
        ];
        return texts.First(text => text.Length <= MaxLength);
    }

    /// <summary>O aviso ao cliente (aprovado em 2026-12-28), só na primeira proposta do pedido.</summary>
    public static string FirstProposal(string category)
        => $"Zelafy: seu pedido de {Ascii(category)} recebeu a primeira proposta. Abra zelafy.com para comparar.";

    /// <summary>O texto de uma decisão sobre os documentos.</summary>
    public static string For(NoticeKind kind) => kind switch
    {
        NoticeKind.Approved => Approved,
        NoticeKind.NeedsAdjustment => NeedsAdjustment,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Aviso sem texto."),
    };

    private static string NewOrder(string what) => $"Zelafy: novo pedido{Ascii(what)}. Abra zelafy.com para enviar sua proposta.";

    /// <summary>O nome sem acento: um acento só já faz o SMS caber em 70 caracteres em vez de 160.</summary>
    private static string Ascii(string name)
        => string.Concat(name.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => c is >= ' ' and <= '~' ? c : ' '));
}
