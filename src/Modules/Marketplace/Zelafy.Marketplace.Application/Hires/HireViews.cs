using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Application.Proposals;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Marketplace.Application.Hires;

/// <summary>
/// A contratação como o cliente a vê. <paramref name="Status"/> é <c>paying</c>, <c>paid</c>, <c>declined</c>, <c>expired</c>
/// ou <c>cancelled</c>; <paramref name="CancelledBy"/>, <c>client</c> ou <c>professional</c>; <paramref name="Method"/>,
/// <c>pix</c> ou <c>card</c>. O nome inteiro e o telefone do profissional só vêm enquanto ela está paga.
/// </summary>
public sealed record HireView(
    Guid Id,
    Guid ProposalId,
    string Status,
    string? CancelledBy,
    string Method,
    int AmountCents,
    bool IncludesMaterial,
    string Details,
    DateOnly Date,
    string Period,
    string Professional,
    string? Phone,
    bool HasPhoto,
    string? PixCode,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset CancellableUntil,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? RefundedAt,
    bool Simulated);

/// <summary>Uma linha de "Serviços contratados". <paramref name="Status"/> é <c>hired</c> ou <c>cancelled</c>.</summary>
public sealed record JobSummaryView(
    Guid Id,
    string Status,
    string? CancelledBy,
    OrderServiceView Service,
    string Neighborhood,
    string City,
    string State,
    DateOnly Date,
    string Period,
    int AmountCents);

/// <summary>
/// O serviço contratado, como o profissional o vê. <paramref name="Contact"/> tem o que só aparece depois do pagamento, e some
/// se o serviço foi cancelado.
/// </summary>
public sealed record JobView(
    JobSummaryView Summary,
    string Client,
    JobContactView? Contact,
    IReadOnlyList<OrderAnswerView> Answers,
    string Description,
    int Photos,
    bool IncludesMaterial,
    string Details,
    int FeeCents,
    DateTimeOffset HiredAt,
    DateTimeOffset? CancelledAt);

public sealed record JobContactView(string? Phone, OrderAddressView Address);

/// <summary>
/// O que a página de contratar mostra antes do pagamento. <paramref name="FreeCancellationUntil"/> é nulo se já não dá tempo
/// de desfazer sozinho; <paramref name="Available"/> diz se dá para pagar agora.
/// </summary>
public sealed record CheckoutView(
    OfferView Offer,
    OrderServiceView Service,
    OrderAddressView Address,
    DateTimeOffset? FreeCancellationUntil,
    bool Available,
    bool Simulated);

internal static class HireViews
{
    /// <summary>Uma contratação cujo prazo de pagar passou já aparece como encerrada, mesmo antes de a rotina gravar isso.</summary>
    public static string StatusOf(Hire hire, DateTimeOffset now) => hire.Status switch
    {
        HireStatus.AwaitingPayment => hire.IsPayable(now) ? "paying" : "expired",
        HireStatus.Paid => "paid",
        HireStatus.Declined => "declined",
        HireStatus.Expired => "expired",
        _ => "cancelled",
    };

    public static string? PartyOf(Hire hire) => hire.CancelledBy switch
    {
        HireParty.Client => "client",
        HireParty.Professional => "professional",
        _ => null,
    };

    public static PaymentMethod? MethodOf(string? code) => code switch
    {
        "pix" => PaymentMethod.Pix,
        "card" => PaymentMethod.Card,
        _ => null,
    };

    /// <summary><paramref name="phone"/> só é passado por quem já conferiu que ela está paga (<see cref="HireReader"/>).</summary>
    public static HireView Of(Hire hire, Proposal proposal, UserCard? professional, string? phone, bool simulated, DateTimeOffset now)
    {
        var paid = hire.Status == HireStatus.Paid;
        return new HireView(
            hire.Id,
            hire.ProposalId,
            StatusOf(hire, now),
            PartyOf(hire),
            hire.Method == PaymentMethod.Pix ? "pix" : "card",
            hire.AmountCents,
            proposal.IncludesMaterial,
            proposal.Details,
            hire.Date,
            OrderCodes.Of(hire.Period),
            (paid ? professional?.FullName : professional?.ShortName) ?? ProposalViews.UnknownProfessional,
            phone,
            professional?.PhotoId is not null,
            hire.PixCode,
            hire.ExpiresAt,
            hire.PaidAt,
            hire.CancellableUntil,
            hire.CancelledAt,
            hire.RefundedAt,
            simulated);
    }

    public static JobSummaryView SummaryOf(Hire hire, Order order)
        => new(
            hire.Id,
            hire.Status == HireStatus.Paid ? "hired" : "cancelled",
            PartyOf(hire),
            OrderViews.ServiceOf(order),
            order.Address.Neighborhood,
            order.Address.City,
            order.Address.State,
            hire.Date,
            OrderCodes.Of(hire.Period),
            hire.AmountCents);

    public static JobView JobOf(Hire hire, Order order, Proposal proposal, int photos, UserCard? client, string? phone)
    {
        var hired = hire.Status == HireStatus.Paid;
        return new JobView(
            SummaryOf(hire, order),
            (hired ? client?.FullName : client?.ShortName) ?? ProposalViews.UnknownClient,
            hired ? new JobContactView(phone, OrderViews.AddressOf(order)) : null,
            OrderViews.AnswersOf(order),
            order.Description,
            photos,
            proposal.IncludesMaterial,
            proposal.Details,
            hire.FeeCents,
            hire.PaidAt!.Value,
            hire.CancelledAt);
    }
}
