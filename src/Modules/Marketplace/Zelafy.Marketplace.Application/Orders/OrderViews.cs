using Zelafy.Marketplace.Domain.Orders;

namespace Zelafy.Marketplace.Application.Orders;

/// <summary>
/// Um pedido como quem o fez o vê. <paramref name="Status"/> é <c>open</c> ou <c>cancelled</c>;
/// <paramref name="Photos"/> é quantas fotos ele tem.
/// </summary>
public sealed record OrderView(
    Guid Id,
    string Status,
    OrderServiceView Service,
    IReadOnlyList<OrderAnswerView> Answers,
    OrderAddressView Address,
    string Description,
    OrderScheduleView Schedule,
    int Photos,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CancelledAt);

/// <summary>Uma linha de "Meus pedidos": o bastante para reconhecer o pedido, e quantas propostas há para comparar.</summary>
public sealed record OrderSummaryView(
    Guid Id,
    string Status,
    OrderServiceView Service,
    string Neighborhood,
    string City,
    string State,
    OrderScheduleView Schedule,
    int Proposals,
    DateTimeOffset CreatedAt);

/// <summary>O serviço pedido, com os nomes de quando o pedido foi feito.</summary>
public sealed record OrderServiceView(string Category, string Service, string Icon);

public sealed record OrderAnswerView(string Question, IReadOnlyList<string> Values, bool Common);

public sealed record OrderAddressView(
    string PostalCode,
    string Street,
    string Number,
    string Complement,
    string Neighborhood,
    string City,
    string State);

/// <summary>
/// Quando: <paramref name="Timing"/> é <c>soon</c>, <c>date</c> ou <c>flexible</c>; só <c>date</c> tem o dia e o período
/// (<c>morning</c>, <c>afternoon</c> ou <c>any</c>).
/// </summary>
public sealed record OrderScheduleView(string Timing, DateOnly? Date, string? Period);

/// <summary>Os códigos estáveis que a tela usa no lugar dos nomes do domínio.</summary>
internal static class OrderCodes
{
    private static readonly IReadOnlyDictionary<string, OrderTiming> Timings = new Dictionary<string, OrderTiming>
    {
        ["soon"] = OrderTiming.Soon,
        ["date"] = OrderTiming.OnDate,
        ["flexible"] = OrderTiming.Flexible,
    };

    private static readonly IReadOnlyDictionary<string, DayPeriod> Periods = new Dictionary<string, DayPeriod>
    {
        ["morning"] = DayPeriod.Morning,
        ["afternoon"] = DayPeriod.Afternoon,
        ["any"] = DayPeriod.Any,
    };

    public static string Of(OrderStatus status) => status == OrderStatus.Open ? "open" : "cancelled";

    public static string Of(OrderTiming timing) => Timings.Single(pair => pair.Value == timing).Key;

    public static string Of(DayPeriod period) => Periods.Single(pair => pair.Value == period).Key;

    /// <summary>O "Quando?" que a tela mandou, conferido; nulo se não serve (ver <see cref="OrderSchedule.Create"/>).</summary>
    public static OrderSchedule? ScheduleOf(string? timing, DateOnly? date, string? period, DateTimeOffset now)
        => timing is not null && Timings.TryGetValue(timing, out var when)
            ? OrderSchedule.Create(when, date, period is not null && Periods.TryGetValue(period, out var part) ? part : null, now)
            : null;

    /// <summary>Um dia e um período conferidos pela mesma regra; nulo se não servem.</summary>
    public static OrderSchedule? DayOf(DateOnly? date, string? period, DateTimeOffset now) => ScheduleOf("date", date, period, now);
}

internal static class OrderViews
{
    public static OrderView Of(Order order, int photos)
        => new(
            order.Id,
            OrderCodes.Of(order.Status),
            ServiceOf(order),
            AnswersOf(order),
            new OrderAddressView(
                order.Address.PostalCode,
                order.Address.Street,
                order.Address.Number,
                order.Address.Complement,
                order.Address.Neighborhood,
                order.Address.City,
                order.Address.State),
            order.Description,
            ScheduleOf(order),
            photos,
            order.CreatedAt,
            order.CancelledAt);

    public static OrderSummaryView SummaryOf(Order order, int proposals)
        => new(
            order.Id,
            OrderCodes.Of(order.Status),
            ServiceOf(order),
            order.Address.Neighborhood,
            order.Address.City,
            order.Address.State,
            ScheduleOf(order),
            proposals,
            order.CreatedAt);

    public static IReadOnlyList<OrderAnswerView> AnswersOf(Order order)
        => [.. order.Answers.Select(answer => new OrderAnswerView(answer.Question, answer.Values, answer.Common))];

    public static OrderServiceView ServiceOf(Order order) => new(order.CategoryName, order.ServiceName, order.CategoryIcon);

    public static OrderScheduleView ScheduleOf(Order order)
        => new(
            OrderCodes.Of(order.Schedule.Timing),
            order.Schedule.Date,
            order.Schedule.Period is { } period ? OrderCodes.Of(period) : null);
}
