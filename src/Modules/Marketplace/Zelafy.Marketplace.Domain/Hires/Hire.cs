using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Marketplace.Domain.Hires;

public enum HireStatus
{
    /// <summary>O cliente escolheu e ainda não pagou.</summary>
    AwaitingPayment,

    /// <summary>Pago: o profissional está contratado.</summary>
    Paid,

    /// <summary>O banco recusou o pagamento.</summary>
    Declined,

    /// <summary>Ninguém pagou a tempo, ou o cliente trocou a forma de pagamento. Não dá mais para pagar.</summary>
    Expired,

    /// <summary>Foi paga e desfeita: o cliente recebe tudo de volta.</summary>
    Cancelled,
}

public enum HireParty
{
    Client,
    Professional,
}

/// <summary>
/// A contratação de um profissional por uma proposta, do pagamento em diante. Guarda o valor e a taxa de quando foi feita,
/// para mudar a taxa não mudar o que já foi combinado. Cada tentativa de pagar é uma contratação nova; em cada pedido há no
/// máximo uma à espera do pagamento ou paga.
/// </summary>
public sealed class Hire
{
    /// <summary>Por quanto tempo o Pix pode ser pago.</summary>
    public static readonly TimeSpan TimeToPay = TimeSpan.FromMinutes(30);

    /// <summary>Até quanto antes do serviço o cliente desfaz sozinho, com devolução total.</summary>
    public static readonly TimeSpan FreeCancellation = TimeSpan.FromHours(24);

    // O banco cria por aqui e preenche o resto; o código cria por Start.
    private Hire(Guid id, Guid orderId, Guid proposalId, Guid professionalId, DateTimeOffset createdAt)
    {
        Id = id;
        OrderId = orderId;
        ProposalId = proposalId;
        ProfessionalId = professionalId;
        CreatedAt = createdAt;
    }

    /// <summary>Vem de quem paga (a tela o gera), e é a referência da cobrança no provedor: repetir não cobra duas vezes.</summary>
    public Guid Id { get; }

    public Guid OrderId { get; }

    public Guid ProposalId { get; }

    public Guid ProfessionalId { get; }

    public int AmountCents { get; private init; }

    /// <summary>A parte do Zelafy, já dentro do valor.</summary>
    public int FeeCents { get; private init; }

    public PaymentMethod Method { get; private init; }

    /// <summary>O dia e o período do serviço, os da proposta.</summary>
    public DateOnly Date { get; private init; }

    public DayPeriod Period { get; private init; }

    public HireStatus Status { get; private set; }

    /// <summary>O "copia e cola" do Pix, enquanto se espera o pagamento.</summary>
    public string? PixCode { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? PaidAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public HireParty? CancelledBy { get; private set; }

    /// <summary>Quando o provedor aceitou a devolução; nulo enquanto não aceitou.</summary>
    public DateTimeOffset? RefundedAt { get; private set; }

    public DateTimeOffset ExpiresAt => CreatedAt + TimeToPay;

    /// <summary>O último instante em que o cliente desfaz sozinho.</summary>
    public DateTimeOffset CancellableUntil => LastFreeCancellation(Date, Period);

    /// <summary>Se ainda se espera o pagamento: um prazo que passou conta como encerrado antes mesmo de alguém gravar isso.</summary>
    public bool IsPayable(DateTimeOffset now) => Status == HireStatus.AwaitingPayment && now < ExpiresAt;

    public bool NeedsRefund => Status == HireStatus.Cancelled && RefundedAt is null;

    public static Hire Start(Guid id, Proposal proposal, PaymentMethod method, int feeBasisPoints, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A contratação precisa de um id.", nameof(id));
        }

        return new Hire(id, proposal.OrderId, proposal.Id, proposal.ProfessionalId, now)
        {
            AmountCents = proposal.PriceCents,
            FeeCents = HireFee.Of(proposal.PriceCents, feeBasisPoints),
            Method = method,
            Date = proposal.Date,
            Period = proposal.Period,
        };
    }

    /// <summary>24 horas antes de o serviço começar: a manhã e o "qualquer horário" começam às 8h; a tarde, às 13h.</summary>
    public static DateTimeOffset LastFreeCancellation(DateOnly date, DayPeriod period)
        => OrderSchedule.At(date, period == DayPeriod.Afternoon ? 13 : 8) - FreeCancellation;

    public void WaitForPix(string code)
    {
        Require(HireStatus.AwaitingPayment);
        PixCode = code;
    }

    public void Pay(DateTimeOffset now)
    {
        Require(HireStatus.AwaitingPayment);
        Status = HireStatus.Paid;
        PaidAt = now;
        PixCode = null;
    }

    public void Decline()
    {
        Require(HireStatus.AwaitingPayment);
        Status = HireStatus.Declined;
        PixCode = null;
    }

    public void Expire()
    {
        Require(HireStatus.AwaitingPayment);
        Status = HireStatus.Expired;
        PixCode = null;
    }

    /// <summary>Desfaz uma contratação paga. O valor volta inteiro, seja quem for que desfez.</summary>
    public void Cancel(HireParty by, DateTimeOffset now)
    {
        Require(HireStatus.Paid);
        Status = HireStatus.Cancelled;
        CancelledBy = by;
        CancelledAt = now;
    }

    public void MarkRefunded(DateTimeOffset now)
    {
        if (!NeedsRefund)
        {
            throw new InvalidOperationException("Não há o que devolver.");
        }

        RefundedAt = now;
    }

    private void Require(HireStatus status)
    {
        if (Status != status)
        {
            throw new InvalidOperationException($"A contratação está em {Status}, e não em {status}.");
        }
    }
}
