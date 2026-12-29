using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Proposals;

public enum ProposalStatus
{
    /// <summary>Enviada: o cliente a vê enquanto o dia dela não passa.</summary>
    Sent,

    /// <summary>O profissional a retirou, ou desistiu do serviço depois de contratado; não volta.</summary>
    Withdrawn,

    /// <summary>O cliente a escolheu e pagou.</summary>
    Hired,
}

/// <summary>
/// A proposta de um profissional para um pedido: o valor, o que ele inclui e quando pode fazer. Não se edita, para o cliente
/// nunca comparar um valor que mudou depois: quem quer mudar retira e envia outra. Há no máximo uma enviada por profissional
/// em cada pedido.
/// </summary>
public sealed class Proposal
{
    /// <summary>R$ 10,00.</summary>
    public const int MinPriceCents = 1_000;

    /// <summary>R$ 999.999,99: o que cabe no campo da tela.</summary>
    public const int MaxPriceCents = 99_999_999;

    public const int MinDetailsLength = 10;

    public const int MaxDetailsLength = 500;

    // O banco cria por aqui e preenche o resto; o código cria por Submit.
    private Proposal(Guid id, Guid orderId, Guid professionalId, DateTimeOffset createdAt)
    {
        Id = id;
        OrderId = orderId;
        ProfessionalId = professionalId;
        CreatedAt = createdAt;
    }

    /// <summary>Vem de quem propõe (a tela o gera): enviar duas vezes, por falta de resposta, não cria duas.</summary>
    public Guid Id { get; }

    public Guid OrderId { get; }

    /// <summary>Quem propôs: o id do usuário do Identity.</summary>
    public Guid ProfessionalId { get; }

    public int PriceCents { get; private init; }

    /// <summary>Se o valor já inclui o material, e não só a mão de obra.</summary>
    public bool IncludesMaterial { get; private init; }

    /// <summary>O que está incluso.</summary>
    public string Details { get; private init; } = string.Empty;

    /// <summary>O dia em que o profissional pode fazer, e o período.</summary>
    public DateOnly Date { get; private init; }

    public DayPeriod Period { get; private init; }

    public ProposalStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    /// <summary>Confere tudo e monta a proposta, enviada. O dia segue a regra do pedido: de hoje até 90 dias.</summary>
    public static Result<Proposal> Submit(
        Guid id,
        Guid orderId,
        Guid professionalId,
        int? priceCents,
        bool? includesMaterial,
        string? details,
        OrderSchedule? schedule,
        DateTimeOffset now)
    {
        if (id == Guid.Empty || orderId == Guid.Empty || professionalId == Guid.Empty)
        {
            throw new ArgumentException("A proposta precisa de um id, de um pedido e de um profissional.", nameof(id));
        }

        if (priceCents is not (>= MinPriceCents and <= MaxPriceCents))
        {
            return MarketplaceErrors.InvalidProposalPrice;
        }

        if (includesMaterial is null)
        {
            return MarketplaceErrors.InvalidProposalMaterial;
        }

        if (PlainText.Normalize(details, MaxDetailsLength) is not { Length: >= MinDetailsLength } text)
        {
            return MarketplaceErrors.InvalidProposalDetails;
        }

        if (ContactDetails.AreIn(text))
        {
            return MarketplaceErrors.ProposalHasContact;
        }

        return schedule is { Date: { } date, Period: { } period }
            ? new Proposal(id, orderId, professionalId, now)
            {
                PriceCents = priceCents.Value,
                IncludesMaterial = includesMaterial.Value,
                Details = text,
                Date = date,
                Period = period,
            }
            : MarketplaceErrors.InvalidProposalSchedule;
    }

    /// <summary>Se o cliente a vê: enviada, e o dia dela ainda não passou (em Brasília).</summary>
    public bool IsOffered(DateTimeOffset now) => Status == ProposalStatus.Sent && !IsPast(now);

    public bool IsPast(DateTimeOffset now) => Date < OrderSchedule.TodayAt(now);

    /// <summary>O cliente contratou esta proposta. O dia dela pode ter passado enquanto o pagamento era confirmado.</summary>
    public void Hire()
    {
        if (Status != ProposalStatus.Sent)
        {
            throw new InvalidOperationException($"A proposta está em {Status}: não dá para contratá-la.");
        }

        Status = ProposalStatus.Hired;
    }

    /// <summary>Retira a proposta (a contratada, só quando o profissional desiste do serviço). Falso se ela já estava retirada: repetir não muda nada.</summary>
    public bool Withdraw(DateTimeOffset now)
    {
        if (Status == ProposalStatus.Withdrawn)
        {
            return false;
        }

        Status = ProposalStatus.Withdrawn;
        WithdrawnAt = now;
        return true;
    }
}
