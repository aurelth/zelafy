namespace Zelafy.Marketplace.Domain.Orders;

/// <summary>Quando a pessoa quer o serviço.</summary>
public enum OrderTiming
{
    /// <summary>O quanto antes.</summary>
    Soon,

    /// <summary>Num dia e período que ela escolheu.</summary>
    OnDate,

    /// <summary>Qualquer dia serve.</summary>
    Flexible,
}

public enum DayPeriod
{
    Morning,
    Afternoon,
    Any,
}

/// <summary>O "Quando?" do pedido. O dia e o período só existem em <see cref="OrderTiming.OnDate"/>.</summary>
public sealed record OrderSchedule
{
    /// <summary>Até quantos dias à frente dá para marcar.</summary>
    public const int MaxDaysAhead = 90;

    // O Brasil não tem horário de verão desde 2019, e as cidades atendidas seguem Brasília: um deslocamento fixo basta e não
    // depende de a máquina ter a lista de fusos.
    private static readonly TimeSpan BrasiliaOffset = TimeSpan.FromHours(-3);

    private OrderSchedule(OrderTiming timing, DateOnly? date, DayPeriod? period)
    {
        Timing = timing;
        Date = date;
        Period = period;
    }

    public OrderTiming Timing { get; }

    public DateOnly? Date { get; }

    public DayPeriod? Period { get; }

    /// <summary>O dia de hoje em Brasília.</summary>
    public static DateOnly TodayAt(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(BrasiliaOffset).DateTime);

    /// <summary>Uma hora cheia de um dia, em Brasília.</summary>
    public static DateTimeOffset At(DateOnly date, int hour) => new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, 0)), BrasiliaOffset).ToUniversalTime();

    /// <summary>O começo do dia de hoje em Brasília.</summary>
    public static DateTimeOffset StartOfToday(DateTimeOffset now) => new DateTimeOffset(now.ToOffset(BrasiliaOffset).Date, BrasiliaOffset).ToUniversalTime();

    /// <summary>
    /// O "Quando?" conferido, ou nulo se não serve: um dia escolhido vai de hoje a <see cref="MaxDaysAhead"/> dias e pede o
    /// período. Nas outras escolhas o dia e o período que vierem são ignorados.
    /// </summary>
    public static OrderSchedule? Create(OrderTiming timing, DateOnly? date, DayPeriod? period, DateTimeOffset now)
    {
        if (!Enum.IsDefined(timing))
        {
            return null;
        }

        if (timing != OrderTiming.OnDate)
        {
            return new OrderSchedule(timing, null, null);
        }

        var today = TodayAt(now);
        return date is { } day && period is { } part && Enum.IsDefined(part) && day >= today && day <= today.AddDays(MaxDaysAhead)
            ? new OrderSchedule(timing, day, part)
            : null;
    }
}
