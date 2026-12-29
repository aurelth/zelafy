namespace Zelafy.Marketplace.Domain;

/// <summary>O que a pessoa precisa saber por SMS.</summary>
public enum NoticeKind
{
    /// <summary>A equipe aprovou o cadastro.</summary>
    Approved,

    /// <summary>A equipe pediu um ajuste nos documentos.</summary>
    NeedsAdjustment,

    /// <summary>O Zelafy chegou à cidade em cuja lista de espera a pessoa estava.</summary>
    CityOpened,

    /// <summary>Um pedido novo de um serviço que o profissional faz, numa cidade que ele atende.</summary>
    NewOrder,

    /// <summary>O pedido da pessoa recebeu a primeira proposta.</summary>
    FirstProposal,

    /// <summary>O cliente contratou e pagou o profissional.</summary>
    Hired,

    /// <summary>O cliente desfez a contratação.</summary>
    ClientCancelled,

    /// <summary>O profissional contratado não pode fazer o serviço.</summary>
    ProCancelled,
}

/// <summary>
/// Um aviso por SMS: a decisão sobre os documentos, a chegada do Zelafy à cidade de quem esperava, um pedido novo para o
/// profissional, a primeira proposta para o cliente ou uma contratação feita ou desfeita. Nasce na mesma
/// transação do que ele conta (por isso nunca há decisão sem aviso, nem aviso sem decisão) e é enviado depois, fora da
/// transação: o SMS que falha não desfaz nada, e o aviso é repetido algumas vezes (<see cref="MaxAttempts"/>) com intervalos crescentes antes de se desistir dele.
/// Um aviso nunca é enviado duas vezes por causa de pressa: cada tentativa é reservada antes do envio.
/// </summary>
public sealed class Notice
{
    /// <summary>Quantas vezes se tenta enviar o SMS antes de desistir.</summary>
    public const int MaxAttempts = 3;

    /// <summary>De quantos pedidos novos um profissional é avisado por dia; os outros ele vê no painel.</summary>
    public const int MaxNewOrdersPerDay = 3;

    /// <summary>A espera depois da primeira tentativa que falhou.</summary>
    public static readonly TimeSpan FirstRetryDelay = TimeSpan.FromMinutes(1);

    /// <summary>A espera depois de cada tentativa seguinte que falhou.</summary>
    public static readonly TimeSpan LaterRetryDelay = TimeSpan.FromMinutes(5);

    private Notice(
        Guid id,
        Guid userId,
        NoticeKind kind,
        int? ibgeCode,
        Guid? orderId,
        DateTimeOffset createdAt,
        int attempts,
        DateTimeOffset? lastAttemptAt,
        DateTimeOffset? sentAt,
        DateTimeOffset? gaveUpAt)
    {
        Id = id;
        UserId = userId;
        Kind = kind;
        IbgeCode = ibgeCode;
        OrderId = orderId;
        CreatedAt = createdAt;
        Attempts = attempts;
        LastAttemptAt = lastAttemptAt;
        SentAt = sentAt;
        GaveUpAt = gaveUpAt;
    }

    public Guid Id { get; }

    /// <summary>Quem recebe o aviso.</summary>
    public Guid UserId { get; }

    public NoticeKind Kind { get; }

    /// <summary>A cidade do aviso <see cref="NoticeKind.CityOpened"/>; nulo nos outros.</summary>
    public int? IbgeCode { get; }

    /// <summary>O pedido dos avisos de pedido, proposta e contratação; nulo nos outros.</summary>
    public Guid? OrderId { get; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>Quantas tentativas de envio já foram reservadas.</summary>
    public int Attempts { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    /// <summary>Quando o provedor aceitou o SMS; nulo enquanto não aceitou.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Quando se desistiu do aviso (acabaram as tentativas ou o que ele conta já mudou); nulo se não se desistiu.</summary>
    public DateTimeOffset? GaveUpAt { get; private set; }

    /// <summary>Se o aviso ainda precisa ser enviado: nem enviado, nem desistido.</summary>
    public bool IsPending => SentAt is null && GaveUpAt is null;

    /// <summary>Se já acabaram as tentativas.</summary>
    public bool IsOutOfAttempts => Attempts >= MaxAttempts;

    /// <summary>O aviso de uma decisão sobre os documentos.</summary>
    public static Notice Create(Guid userId, NoticeKind kind, DateTimeOffset now) => New(userId, kind, null, null, now);

    /// <summary>O aviso de que o Zelafy chegou à cidade.</summary>
    public static Notice ForOpenCity(Guid userId, int ibgeCode, DateTimeOffset now) => New(userId, NoticeKind.CityOpened, ibgeCode, null, now);

    /// <summary>O aviso de um pedido, da proposta ou da contratação dele.</summary>
    public static Notice ForOrder(Guid userId, NoticeKind kind, Guid orderId, DateTimeOffset now) => New(userId, kind, null, orderId, now);

    private static Notice New(Guid userId, NoticeKind kind, int? ibgeCode, Guid? orderId, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O aviso precisa de uma pessoa.", nameof(userId));
        }

        return new Notice(Guid.CreateVersion7(now), userId, kind, ibgeCode, orderId, now, 0, null, null, null);
    }

    /// <summary>A espera depois de <paramref name="attemptsMade"/> tentativas que falharam.</summary>
    public static TimeSpan RetryDelayAfter(int attemptsMade) => attemptsMade <= 1 ? FirstRetryDelay : LaterRetryDelay;

    /// <summary>
    /// Se já é hora de olhar para o aviso: ele está pendente e a espera da última tentativa passou (ou ainda não houve
    /// tentativa). Um aviso sem tentativas sobrando também aparece aqui, para ser encerrado: uma queda no meio da última
    /// tentativa não o deixa pendente para sempre.
    /// </summary>
    public bool IsDue(DateTimeOffset now)
        => IsPending && (LastAttemptAt is null || now >= LastAttemptAt.Value + RetryDelayAfter(Attempts));

    /// <summary>Reserva mais uma tentativa de envio. Só vale para um aviso pendente que ainda tem tentativas.</summary>
    public void StartAttempt(DateTimeOffset now)
    {
        if (!IsPending || IsOutOfAttempts)
        {
            throw new InvalidOperationException("O aviso não está mais para ser enviado.");
        }

        Attempts++;
        LastAttemptAt = now;
    }

    /// <summary>O provedor aceitou o SMS.</summary>
    public void MarkSent(DateTimeOffset now)
    {
        if (!IsPending)
        {
            throw new InvalidOperationException("O aviso já foi dado por encerrado.");
        }

        SentAt = now;
    }

    /// <summary>Desiste do aviso: ele não será mais enviado.</summary>
    public void GiveUp(DateTimeOffset now)
    {
        if (!IsPending)
        {
            throw new InvalidOperationException("O aviso já foi dado por encerrado.");
        }

        GaveUpAt = now;
    }
}
