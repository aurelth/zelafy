using System.Globalization;
using System.Text;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;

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
        => Fitting(
            NewOrder($" em {city}: {category}, {service}"),
            NewOrder($" em {city}: {category}"),
            NewOrder($" em {city}"));

    /// <summary>O aviso ao cliente (aprovado em 2026-12-28), só na primeira proposta do pedido.</summary>
    public static string FirstProposal(string category)
        => $"Zelafy: seu pedido de {Ascii(category)} recebeu a primeira proposta. Abra zelafy.com para comparar.";

    /// <summary>O aviso ao profissional contratado (aprovado em 2026-12-28). O que não cabe sai como em <see cref="NewOrder(string, string, string)"/>.</summary>
    public static string Hired(string category, string service, DateOnly date, DayPeriod period)
    {
        var when = $"{Day(date)}{PeriodOf(period)}";
        return Fitting(Hired($" {category}, {service}, {when}."), Hired($" {category}, {when}."), Hired($" {when}."));
    }

    /// <summary>O aviso ao profissional de que o cliente desfez a contratação (aprovado em 2026-12-28).</summary>
    public static string ClientCancelled(string category, string service, DateOnly date)
        => Fitting(ClientCancelled($" de {category}, {service},", date), ClientCancelled($" de {category},", date), ClientCancelled(string.Empty, date));

    /// <summary>O aviso ao cliente de que o profissional não pode fazer o serviço (aprovado em 2026-12-28).</summary>
    public static string ProCancelled(DateOnly date)
        => $"Zelafy: o profissional nao podera fazer o servico de {Day(date)}. Seu dinheiro vai voltar. Abra zelafy.com para escolher outra proposta.";

    /// <summary>O texto de uma decisão sobre os documentos.</summary>
    public static string For(NoticeKind kind) => kind switch
    {
        NoticeKind.Approved => Approved,
        NoticeKind.NeedsAdjustment => NeedsAdjustment,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Aviso sem texto."),
    };

    /// <summary>O primeiro que cabe num SMS: os nomes vêm do catálogo e podem ser longos.</summary>
    private static string Fitting(params string[] texts) => texts.First(text => text.Length <= MaxLength);

    private static string Hired(string what) => $"Zelafy: voce foi contratado!{Ascii(what)} Abra zelafy.com para ver o endereco.";

    private static string ClientCancelled(string what, DateOnly date)
        => $"Zelafy: o cliente cancelou o servico{Ascii(what)} de {Day(date)}. Veja em zelafy.com.";

    private static string Day(DateOnly date) => date.ToString("dd'/'MM", CultureInfo.InvariantCulture);

    private static string PeriodOf(DayPeriod period) => period switch
    {
        DayPeriod.Morning => " de manha",
        DayPeriod.Afternoon => " a tarde",
        _ => string.Empty,
    };

    private static string NewOrder(string what) => $"Zelafy: novo pedido{Ascii(what)}. Abra zelafy.com para enviar sua proposta.";

    /// <summary>O nome sem acento: um acento só já faz o SMS caber em 70 caracteres em vez de 160.</summary>
    private static string Ascii(string name)
        => string.Concat(name.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => c is >= ' ' and <= '~' ? c : ' '));
}
