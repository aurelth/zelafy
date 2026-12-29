using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.WithdrawProposal;

/// <summary>
/// Retira uma proposta do próprio profissional: o cliente deixa de vê-la. Repetir não muda nada. A que o cliente está
/// pagando, ou já contratou, não se retira.
/// </summary>
public sealed record WithdrawProposalCommand(Guid ProfessionalId, Guid ProposalId) : ICommand;

internal sealed class WithdrawProposalHandler(
    IProposalRepository proposals,
    IOrderRepository orders,
    IHireRepository hires,
    HireSettlement settlement,
    TimeProvider time) : ICommandHandler<WithdrawProposalCommand>
{
    public async Task<Result> Handle(WithdrawProposalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await proposals.Find(command.ProposalId, cancellationToken) is not { } seen
            || seen.ProfessionalId != command.ProfessionalId
            || await proposals.FindOrder(seen.OrderId, cancellationToken) is not { } order)
        {
            return Result.Failure(MarketplaceErrors.ProposalNotFound);
        }

        await orders.Lock(order.ClientId, cancellationToken);
        var proposal = (await proposals.Find(command.ProposalId, cancellationToken))!;
        if (proposal.Status == ProposalStatus.Hired)
        {
            return Result.Failure(MarketplaceErrors.ProposalHired);
        }

        var now = time.GetUtcNow();
        if (await hires.FindCurrent(proposal.OrderId, cancellationToken) is { } paying && paying.ProposalId == proposal.Id)
        {
            // O prazo de pagar passou e a rotina ainda não encerrou: encerra-se agora. Se foi paga no último instante, vale.
            if (paying.IsPayable(now) || !await settlement.Close(paying, (await proposals.FindOrder(proposal.OrderId, cancellationToken))!, cancellationToken))
            {
                return Result.Failure(MarketplaceErrors.ProposalBeingPaid);
            }
        }

        if (proposal.Withdraw(now))
        {
            await proposals.Withdraw(proposal, cancellationToken);
        }

        return Result.Success();
    }
}
