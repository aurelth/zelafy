using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Application.Proposals;

/// <summary>Um pedido que o profissional pode orçar. Do endereço, só o bairro e a cidade.</summary>
public sealed record OpenOrderView(
    Guid Id,
    OrderServiceView Service,
    string Neighborhood,
    string City,
    string State,
    OrderScheduleView Schedule,
    int Photos,
    DateTimeOffset CreatedAt);

/// <summary>
/// O pedido aberto pelo profissional: o que ele precisa para orçar, sem o endereço completo nem o celular.
/// <paramref name="Client"/> é o nome curto ("Marina S."); <paramref name="Proposal"/> é a proposta que ele já enviou, se há.
/// </summary>
public sealed record OpenOrderDetailView(
    Guid Id,
    string Client,
    OrderServiceView Service,
    string Neighborhood,
    string City,
    string State,
    IReadOnlyList<OrderAnswerView> Answers,
    string Description,
    OrderScheduleView Schedule,
    int Photos,
    DateTimeOffset CreatedAt,
    ProposalView? Proposal);

/// <summary>
/// A proposta como quem a enviou a vê. <paramref name="Status"/> é <c>sent</c>, <c>expired</c> (o dia dela passou e o
/// cliente não a vê mais) ou <c>order-cancelled</c>; <paramref name="Period"/>, <c>morning</c>, <c>afternoon</c> ou <c>any</c>.
/// </summary>
public sealed record ProposalView(
    Guid Id,
    string Status,
    int PriceCents,
    bool IncludesMaterial,
    string Details,
    DateOnly Date,
    string Period,
    DateTimeOffset CreatedAt);

/// <summary>Uma linha de "Propostas enviadas".</summary>
public sealed record SentProposalView(
    Guid OrderId,
    OrderServiceView Service,
    string Neighborhood,
    string City,
    string State,
    ProposalView Proposal);

/// <summary>Uma proposta como o cliente a compara. <paramref name="HasPhoto"/> diz se o profissional tem foto de perfil.</summary>
public sealed record OfferView(
    Guid Id,
    string Professional,
    bool HasPhoto,
    int PriceCents,
    bool IncludesMaterial,
    string Details,
    DateOnly Date,
    string Period,
    DateTimeOffset CreatedAt);

/// <summary>
/// A proposta com o perfil de quem a enviou: os serviços e as cidades são os códigos ligados no catálogo, na ordem dele. É o
/// único jeito de um cliente ver esse perfil.
/// </summary>
public sealed record OfferProfileView(OfferView Offer, string About, IReadOnlyList<string> Services, IReadOnlyList<string> Cities);

internal static class ProposalViews
{
    /// <summary>O nome que se mostra de quem não tem nome (não deveria acontecer: todos concluíram o cadastro).</summary>
    public const string UnknownClient = "Cliente";

    public const string UnknownProfessional = "Profissional";

    public static OpenOrderView Of(Order order, int photos)
        => new(
            order.Id,
            OrderViews.ServiceOf(order),
            order.Address.Neighborhood,
            order.Address.City,
            order.Address.State,
            OrderViews.ScheduleOf(order),
            photos,
            order.CreatedAt);

    public static OpenOrderDetailView DetailOf(Order order, string client, int photos, Proposal? proposal, DateTimeOffset now)
        => new(
            order.Id,
            client,
            OrderViews.ServiceOf(order),
            order.Address.Neighborhood,
            order.Address.City,
            order.Address.State,
            OrderViews.AnswersOf(order),
            order.Description,
            OrderViews.ScheduleOf(order),
            photos,
            order.CreatedAt,
            proposal is null ? null : Of(proposal, order, now));

    public static ProposalView Of(Proposal proposal, Order order, DateTimeOffset now)
        => new(
            proposal.Id,
            order.Status == OrderStatus.Cancelled ? "order-cancelled" : proposal.IsPast(now) ? "expired" : "sent",
            proposal.PriceCents,
            proposal.IncludesMaterial,
            proposal.Details,
            proposal.Date,
            OrderCodes.Of(proposal.Period),
            proposal.CreatedAt);

    public static SentProposalView SentOf(ProposalOfOrder row, DateTimeOffset now)
        => new(
            row.Order.Id,
            OrderViews.ServiceOf(row.Order),
            row.Order.Address.Neighborhood,
            row.Order.Address.City,
            row.Order.Address.State,
            Of(row.Proposal, row.Order, now));

    public static OfferView OfferOf(Proposal proposal, UserCard? professional)
        => new(
            proposal.Id,
            professional?.ShortName ?? UnknownProfessional,
            professional?.PhotoId is not null,
            proposal.PriceCents,
            proposal.IncludesMaterial,
            proposal.Details,
            proposal.Date,
            OrderCodes.Of(proposal.Period),
            proposal.CreatedAt);
}
