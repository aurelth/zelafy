using System.Collections.Concurrent;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Payments;

/// <summary>
/// O provedor de mentira: guarda as cobranças na memória do processo e nenhum dinheiro anda. O cartão é aprovado, menos com
/// o código <see cref="DeclinedCard"/>; o Pix espera até alguém chamar <see cref="Approve"/>. Depois de um reinício ele não
/// conhece mais as cobranças: as que esperavam contam como canceladas, e a devolução é aceita.
/// </summary>
internal sealed class SimulatedPaymentGateway : IPaymentGateway, ISimulatedPayments
{
    /// <summary>O código que a tela manda para um cartão de teste que o banco recusa.</summary>
    public const string DeclinedCard = "simulated-declined";

    private readonly ConcurrentDictionary<Guid, PaymentState> _charges = new();

    public bool IsAvailable => true;

    public bool IsSimulated => true;

    public Task<PaymentState> Charge(PaymentCharge charge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(charge);

        return Task.FromResult(_charges.GetOrAdd(charge.Reference, _ => charge switch
        {
            { Method: PaymentMethod.Pix } => new PaymentState(PaymentStatus.Pending, $"PIX-DE-TESTE-NAO-PAGUE-{charge.Reference:N}"),
            { CardToken: DeclinedCard } => new PaymentState(PaymentStatus.Declined),
            _ => new PaymentState(PaymentStatus.Approved),
        }));
    }

    public Task<PaymentState> Find(Guid reference, CancellationToken cancellationToken)
        => Task.FromResult(_charges.GetValueOrDefault(reference) ?? new PaymentState(PaymentStatus.Cancelled));

    public Task<PaymentState> Cancel(Guid reference, CancellationToken cancellationToken)
        => Task.FromResult(_charges.AddOrUpdate(
            reference,
            _ => new PaymentState(PaymentStatus.Cancelled),
            (_, state) => state.Status == PaymentStatus.Pending ? new PaymentState(PaymentStatus.Cancelled) : state));

    public Task<bool> Refund(Guid reference, CancellationToken cancellationToken) => Task.FromResult(true);

    public void Approve(Guid reference)
    {
        if (_charges.TryGetValue(reference, out var state) && state.Status == PaymentStatus.Pending)
        {
            // Se foi cancelada neste meio tempo, a troca não acontece.
            _charges.TryUpdate(reference, new PaymentState(PaymentStatus.Approved), state);
        }
    }
}
