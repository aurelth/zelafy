using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Orders;

public enum OrderStatus
{
    /// <summary>Enviado, à espera das propostas dos profissionais.</summary>
    Open,

    /// <summary>A própria pessoa cancelou; não volta.</summary>
    Cancelled,

    /// <summary>A pessoa contratou e pagou um profissional.</summary>
    Hired,
}

/// <summary>
/// Um pedido de serviço. Guarda uma cópia do que a pessoa escolheu e respondeu (os nomes, as perguntas), para ele continuar
/// dizendo a mesma coisa depois que o catálogo mudar. Não se edita: quem quer mudar cancela e faz outro, para nenhum
/// profissional propor sobre um pedido que virou outro.
/// </summary>
public sealed class Order
{
    public const int MinDescriptionLength = 10;

    public const int MaxDescriptionLength = 500;

    /// <summary>Quantos pedidos abertos uma pessoa pode ter ao mesmo tempo.</summary>
    public const int MaxOpenPerClient = 10;

    /// <summary>Por quantos dias um pedido sem dia marcado recebe propostas; o de dia marcado recebe até esse dia.</summary>
    public const int DaysTakingProposals = 30;

    // O banco cria por aqui e preenche o resto; o código cria por Submit.
    private Order(Guid id, Guid clientId, DateTimeOffset createdAt)
    {
        Id = id;
        ClientId = clientId;
        CreatedAt = createdAt;
    }

    /// <summary>Vem de quem pede (a tela o gera): enviar o mesmo pedido duas vezes, por falta de resposta, não cria dois.</summary>
    public Guid Id { get; }

    /// <summary>Quem pediu: o id do usuário do Identity.</summary>
    public Guid ClientId { get; }

    public string CategoryCode { get; private init; } = string.Empty;

    public string CategoryName { get; private init; } = string.Empty;

    public string CategoryIcon { get; private init; } = string.Empty;

    public string ServiceCode { get; private init; } = string.Empty;

    public string ServiceName { get; private init; } = string.Empty;

    public IReadOnlyList<OrderAnswer> Answers { get; private init; } = [];

    public OrderAddress Address { get; private init; } = null!;

    public string Description { get; private init; } = string.Empty;

    public OrderSchedule Schedule { get; private init; } = null!;

    public OrderStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>Confere a descrição e monta o pedido, aberto. As outras partes já chegam conferidas.</summary>
    public static Result<Order> Submit(
        Guid id,
        Guid clientId,
        ServiceCategory category,
        CatalogService service,
        IReadOnlyList<OrderAnswer> answers,
        OrderAddress address,
        string? description,
        OrderSchedule schedule,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(answers);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(schedule);
        if (id == Guid.Empty || clientId == Guid.Empty)
        {
            throw new ArgumentException("O pedido precisa de um id e de uma pessoa.", nameof(id));
        }

        if (PlainText.Normalize(description, MaxDescriptionLength) is not { Length: >= MinDescriptionLength } text)
        {
            return MarketplaceErrors.InvalidOrderDescription;
        }

        // Os profissionais leem as duas coisas antes do pagamento.
        if (ContactDetails.AreIn(text) || answers.Any(answer => answer.Values.Any(ContactDetails.AreIn)))
        {
            return MarketplaceErrors.OrderHasContact;
        }

        return new Order(id, clientId, now)
        {
            CategoryCode = category.Code,
            CategoryName = category.Name,
            CategoryIcon = category.Icon,
            ServiceCode = service.Code,
            ServiceName = service.Name,
            Answers = answers,
            Address = address,
            Description = text,
            Schedule = schedule,
        };
    }

    /// <summary>
    /// Se os profissionais ainda podem propor: o pedido está aberto e o dia que a pessoa queria não passou ou, sem dia
    /// marcado, ele tem no máximo <see cref="DaysTakingProposals"/> dias. Para quem pediu, ele continua aberto.
    /// </summary>
    public bool TakesProposals(DateTimeOffset now)
        => Status == OrderStatus.Open
            && (Schedule.Date is { } date ? date >= OrderSchedule.TodayAt(now) : CreatedAt >= OldestTakingProposals(now));

    /// <summary>O pedido sem dia marcado mais antigo que ainda recebe propostas.</summary>
    public static DateTimeOffset OldestTakingProposals(DateTimeOffset now) => now.AddDays(-DaysTakingProposals);

    /// <summary>Um profissional foi contratado e pago: o pedido para de receber propostas.</summary>
    public void Hire()
    {
        Require(OrderStatus.Open);
        Status = OrderStatus.Hired;
    }

    /// <summary>O profissional contratado desistiu: o pedido volta a receber propostas.</summary>
    public void Reopen()
    {
        Require(OrderStatus.Hired);
        Status = OrderStatus.Open;
    }

    /// <summary>Cancela o pedido. Falso se ele já estava cancelado: repetir não muda nada.</summary>
    public bool Cancel(DateTimeOffset now)
    {
        if (Status == OrderStatus.Cancelled)
        {
            return false;
        }

        Status = OrderStatus.Cancelled;
        CancelledAt = now;
        return true;
    }

    private void Require(OrderStatus status)
    {
        if (Status != status)
        {
            throw new InvalidOperationException($"O pedido está em {Status}, e não em {status}.");
        }
    }
}
