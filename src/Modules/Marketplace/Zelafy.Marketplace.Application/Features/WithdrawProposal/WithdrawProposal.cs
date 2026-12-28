using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.WithdrawProposal;

/// <summary>Retira uma proposta do próprio profissional: o cliente deixa de vê-la. Repetir não muda nada.</summary>
public sealed record WithdrawProposalCommand(Guid ProfessionalId, Guid ProposalId) : ICommand;

internal sealed class WithdrawProposalHandler(IProposalRepository proposals, IOrderRepository orders, TimeProvider time)
    : ICommandHandler<WithdrawProposalCommand>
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
        if (proposal.Withdraw(time.GetUtcNow()))
        {
            await proposals.Withdraw(proposal, cancellationToken);
        }

        return Result.Success();
    }
}
