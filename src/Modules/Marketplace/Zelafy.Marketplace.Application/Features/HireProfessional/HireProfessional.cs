using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Payments;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.HireProfessional;

/// <summary>
/// O primeiro passo de contratar: grava a contratação, à espera do pagamento, antes de qualquer cobrança. Assim um
/// pagamento nunca fica sem dono, mesmo que a API caia no meio: a rotina acha a contratação e pergunta ao provedor. Devolve
/// a contratação a cobrar em seguida (<see cref="ChargeHireCommand"/>).
/// </summary>
public sealed record StartHireCommand(Guid ClientId, Guid OrderId, HireInput Hire) : ICommand<Guid>;

/// <summary>O segundo passo: cobra e devolve como ficou. Repetir não cobra de novo.</summary>
public sealed record ChargeHireCommand(Guid ClientId, Guid OrderId, Guid HireId, HireInput Hire) : ICommand<HireView>;

/// <summary>
/// O que a tela manda para contratar. <paramref name="Method"/> é <c>pix</c> ou <c>card</c>; <paramref name="CardToken"/> é o
/// código que o provedor deu ao navegador no lugar do cartão. O CPF, o e-mail e o código só passam para o provedor.
/// </summary>
public sealed record HireInput(Guid Id, Guid ProposalId, string? Method, string? Cpf, string? Email, string? CardToken)
{
    public const int MaxCardTokenLength = 200;

    /// <summary>Nunca os dados de quem paga: um registro qualquer que escreva este objeto não os revela.</summary>
    public override string ToString() => nameof(HireInput);

    internal Result<Payment> Check()
    {
        var payer = PayerData.Create(Cpf, Email);
        if (payer.IsFailure)
        {
            return Result.Failure<Payment>(payer.Error);
        }

        return HireViews.MethodOf(Method) switch
        {
            PaymentMethod.Pix => new Payment(PaymentMethod.Pix, payer.Value, null),
            PaymentMethod.Card when CardToken is { Length: > 0 and <= MaxCardTokenLength } => new Payment(PaymentMethod.Card, payer.Value, CardToken),
            _ => MarketplaceErrors.InvalidPaymentMethod,
        };
    }

    internal sealed record Payment(PaymentMethod Method, Payer Payer, string? CardToken);
}

internal sealed class StartHireHandler(
    IOrderRepository orders,
    IProposalRepository proposals,
    IHireRepository hires,
    HireSettlement settlement,
    IPaymentGateway gateway,
    IOptions<HiringOptions> options,
    TimeProvider time) : ICommandHandler<StartHireCommand, Guid>
{
    public async Task<Result<Guid>> Handle(StartHireCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!gateway.IsAvailable || options.Value.FeeBasisPoints is not { } fee)
        {
            return MarketplaceErrors.HiringUnavailable;
        }

        var input = command.Hire;
        var payment = input.Check();
        if (payment.IsFailure)
        {
            return Result.Failure<Guid>(payment.Error);
        }

        await orders.Lock(command.ClientId, cancellationToken);
        if (await orders.Find(command.ClientId, command.OrderId, cancellationToken) is not { } order)
        {
            return MarketplaceErrors.OrderNotFound;
        }

        if (input.Id == Guid.Empty)
        {
            return MarketplaceErrors.HireNotFound;
        }

        if (await hires.Find(input.Id, cancellationToken) is { } same)
        {
            // O id é sorteado na tela: o mesmo é a mesma tentativa; o de outro pedido não é desta pessoa.
            return same.OrderId == order.Id ? same.Id : MarketplaceErrors.HireNotFound;
        }

        if (order.Status == OrderStatus.Hired)
        {
            return MarketplaceErrors.OrderHired;
        }

        var now = time.GetUtcNow();
        var offered = order.Status == OrderStatus.Open ? await proposals.ListOffered([order.Id], now, cancellationToken) : [];
        if (offered.SingleOrDefault(offer => offer.Id == input.ProposalId) is not { } proposal)
        {
            return MarketplaceErrors.ProposalNotFound;
        }

        // Quem volta e troca o Pix pelo cartão não pode pagar duas vezes: a tentativa anterior é encerrada no provedor. Se
        // ela acabou de ser paga, é ela que vale.
        if (await hires.FindCurrent(order.Id, cancellationToken) is { } previous && !await settlement.Close(previous, order, cancellationToken))
        {
            return previous.Id;
        }

        var hire = Hire.Start(input.Id, proposal, payment.Value.Method, fee, now);
        await hires.Add(hire, cancellationToken);
        return hire.Id;
    }
}

internal sealed class ChargeHireHandler(
    IOrderRepository orders,
    IHireRepository hires,
    HireSettlement settlement,
    HireReader reader,
    IPaymentGateway gateway,
    TimeProvider time) : ICommandHandler<ChargeHireCommand, HireView>
{
    public async Task<Result<HireView>> Handle(ChargeHireCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var payment = command.Hire.Check();
        if (payment.IsFailure)
        {
            return Result.Failure<HireView>(payment.Error);
        }

        await orders.Lock(command.ClientId, cancellationToken);
        if (await orders.Find(command.ClientId, command.OrderId, cancellationToken) is not { } order
            || await hires.Find(command.HireId, cancellationToken) is not { } hire
            || hire.OrderId != order.Id)
        {
            return MarketplaceErrors.HireNotFound;
        }

        if (hire.IsPayable(time.GetUtcNow()) && hire.PixCode is null)
        {
            // Vale o que foi gravado no primeiro passo, e não o que a tela mandou de novo.
            var state = await gateway.Charge(
                new PaymentCharge(
                    hire.Id,
                    hire.AmountCents,
                    hire.Method,
                    $"Zelafy: {order.CategoryName}, {order.ServiceName}",
                    payment.Value.Payer,
                    hire.Method == PaymentMethod.Card ? payment.Value.CardToken : null,
                    hire.ExpiresAt),
                cancellationToken);
            await settlement.Apply(hire, order, state, cancellationToken);
        }

        return await reader.Show(hire, cancellationToken);
    }
}
