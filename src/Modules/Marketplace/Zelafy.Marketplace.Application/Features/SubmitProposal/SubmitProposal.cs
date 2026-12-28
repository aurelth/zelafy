using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Application.Proposals;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.SubmitProposal;

/// <summary>
/// Envia a proposta de um profissional verificado para um pedido que ele alcança. O <paramref name="ProfessionalId"/> vem do
/// token de acesso. Enviar de novo o mesmo <see cref="ProposalInput.Id"/> devolve a proposta que já existe. Na primeira
/// proposta do pedido, o cliente é avisado por SMS.
/// </summary>
public sealed record SubmitProposalCommand(Guid ProfessionalId, Guid OrderId, ProposalInput Proposal) : ICommand<ProposalView>;

/// <summary>A proposta como a tela a manda; <paramref name="Period"/> é o código de <see cref="ProposalView"/>.</summary>
public sealed record ProposalInput(
    Guid Id,
    int? PriceCents,
    bool? IncludesMaterial,
    string? Details,
    DateOnly? Date,
    string? Period);

internal sealed class SubmitProposalHandler(
    IProposalRepository proposals,
    IOrderRepository orders,
    IProfessionalProfileRepository profiles,
    ICatalogRepository catalog,
    INoticeRepository notices,
    TimeProvider time) : ICommandHandler<SubmitProposalCommand, ProposalView>
{
    public async Task<Result<ProposalView>> Handle(SubmitProposalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var reach = await profiles.ReachOf(catalog, command.ProfessionalId, cancellationToken);
        if (reach.IsFailure)
        {
            return Result.Failure<ProposalView>(reach.Error);
        }

        if (await proposals.FindOrder(command.OrderId, cancellationToken) is not { } seen || !reach.Value.Covers(seen))
        {
            return MarketplaceErrors.OrderNotFound;
        }

        // A trava é a mesma do cancelamento: um pedido não é cancelado no meio do envio, e duas propostas ao mesmo tempo
        // passam uma de cada vez.
        await orders.Lock(seen.ClientId, cancellationToken);
        var order = (await proposals.FindOrder(command.OrderId, cancellationToken))!;
        var now = time.GetUtcNow();

        if (await proposals.FindSent(order.Id, command.ProfessionalId, cancellationToken) is { } sent)
        {
            return sent.Id == command.Proposal.Id ? ProposalViews.Of(sent, order, now) : MarketplaceErrors.ProposalAlreadySent;
        }

        if (!order.TakesProposals(now))
        {
            return MarketplaceErrors.OrderClosedToProposals;
        }

        var input = command.Proposal;
        if (input.Id == Guid.Empty || await proposals.Find(input.Id, cancellationToken) is not null)
        {
            // O id é sorteado na tela: um que já existe é de uma proposta retirada, ou de outra pessoa.
            return MarketplaceErrors.ProposalNotFound;
        }

        var submitted = Proposal.Submit(
            input.Id,
            order.Id,
            command.ProfessionalId,
            input.PriceCents,
            input.IncludesMaterial,
            input.Details,
            OrderCodes.DayOf(input.Date, input.Period, now),
            now);
        if (submitted.IsFailure)
        {
            return Result.Failure<ProposalView>(submitted.Error);
        }

        var isFirst = !await proposals.HadAny(order.Id, cancellationToken);
        await proposals.Add(submitted.Value, cancellationToken);
        if (isFirst)
        {
            await notices.Add(Notice.ForOrder(order.ClientId, NoticeKind.FirstProposal, order.Id, now), cancellationToken);
        }

        return ProposalViews.Of(submitted.Value, order, now);
    }
}
