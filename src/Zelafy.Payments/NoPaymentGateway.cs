using Zelafy.SharedKernel.Payments;

namespace Zelafy.Payments;

/// <summary>Nenhum provedor ligado. Quem chama olha <see cref="IsAvailable"/> antes: chegar aqui é erro de programação.</summary>
internal sealed class NoPaymentGateway : IPaymentGateway
{
    public bool IsAvailable => false;

    public bool IsSimulated => false;

    public Task<PaymentState> Charge(PaymentCharge charge, CancellationToken cancellationToken) => throw NotConfigured();

    public Task<PaymentState> Find(Guid reference, CancellationToken cancellationToken) => throw NotConfigured();

    public Task<PaymentState> Cancel(Guid reference, CancellationToken cancellationToken) => throw NotConfigured();

    public Task<bool> Refund(Guid reference, CancellationToken cancellationToken) => throw NotConfigured();

    private static InvalidOperationException NotConfigured() => new($"Nenhum provedor de pagamentos em {PaymentOptions.SectionName}:Provider.");
}
