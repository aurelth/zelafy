using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.CancelOrder;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.CancelHire;

/// <summary>
/// O cliente desfaz a contratação, até 24 horas antes do serviço: o pedido é cancelado, o profissional é avisado e o valor
/// volta inteiro (quem pede a devolução ao provedor é a rotina). Repetir não muda nada.
/// </summary>
public sealed record CancelHireCommand(Guid ClientId, Guid OrderId) : ICommand;

/// <summary>
/// O profissional não pode fazer o serviço: o cliente é avisado, recebe tudo de volta e o pedido volta a receber propostas.
/// Repetir não muda nada.
/// </summary>
public sealed record LeaveJobCommand(Guid ProfessionalId, Guid HireId) : ICommand;

internal sealed class CancelHireHandler(
    IOrderRepository orders,
    IHireRepository hires,
    IDiscardedDocumentRepository discards,
    INoticeRepository notices,
    TimeProvider time) : ICommandHandler<CancelHireCommand>
{
    public async Task<Result> Handle(CancelHireCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await orders.Lock(command.ClientId, cancellationToken);
        if (await orders.Find(command.ClientId, command.OrderId, cancellationToken) is not { } order
            || await hires.FindLatest(order.Id, cancellationToken) is not { Status: HireStatus.Paid or HireStatus.Cancelled } hire)
        {
            return Result.Failure(MarketplaceErrors.HireNotFound);
        }

        if (hire.Status == HireStatus.Cancelled)
        {
            return Result.Success();
        }

        var now = time.GetUtcNow();
        if (now > hire.CancellableUntil)
        {
            return Result.Failure(MarketplaceErrors.TooLateToCancelHire);
        }

        hire.Cancel(HireParty.Client, now);
        await hires.Update(hire, cancellationToken);
        await orders.CancelWithPhotos(order, discards, now, cancellationToken);
        await notices.Add(Notice.ForOrder(hire.ProfessionalId, NoticeKind.ClientCancelled, order.Id, now), cancellationToken);
        return Result.Success();
    }
}

internal sealed class LeaveJobHandler(
    IOrderRepository orders,
    IProposalRepository proposals,
    IHireRepository hires,
    INoticeRepository notices,
    TimeProvider time) : ICommandHandler<LeaveJobCommand>
{
    public async Task<Result> Handle(LeaveJobCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await hires.Find(command.HireId, cancellationToken) is not { } seen
            || seen.ProfessionalId != command.ProfessionalId
            || await proposals.FindOrder(seen.OrderId, cancellationToken) is not { } known)
        {
            return Result.Failure(MarketplaceErrors.HireNotFound);
        }

        await orders.Lock(known.ClientId, cancellationToken);
        var hire = (await hires.Find(command.HireId, cancellationToken))!;
        if (hire.Status == HireStatus.Cancelled)
        {
            return Result.Success();
        }

        if (hire.Status != HireStatus.Paid)
        {
            return Result.Failure(MarketplaceErrors.HireNotFound);
        }

        var now = time.GetUtcNow();
        var order = (await proposals.FindOrder(hire.OrderId, cancellationToken))!;
        var proposal = (await proposals.Find(hire.ProposalId, cancellationToken))!;
        hire.Cancel(HireParty.Professional, now);
        order.Reopen();
        proposal.Withdraw(now);

        await hires.Update(hire, cancellationToken);
        await hires.UpdateParties(order, proposal, cancellationToken);
        await notices.Add(Notice.ForOrder(order.ClientId, NoticeKind.ProCancelled, order.Id, now), cancellationToken);
        return Result.Success();
    }
}
