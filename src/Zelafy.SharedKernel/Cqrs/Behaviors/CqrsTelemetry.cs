using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Nomes da telemetria do pipeline do CQRS. A API registra <see cref="Name"/> no OpenTelemetry
/// (rastros e métricas); os nomes das marcas são o contrato com painéis e consultas de log.
/// </summary>
public static class CqrsTelemetry
{
    /// <summary>Nome da fonte de atividades (rastros) e do medidor (métricas).</summary>
    public const string Name = "Zelafy.Cqrs";

    public const string RequestCountName = "zelafy.cqrs.requests";

    public const string RequestDurationName = "zelafy.cqrs.request.duration";

    public const string RequestNameTag = "zelafy.request.name";

    public const string RequestKindTag = "zelafy.request.kind";

    public const string OutcomeTag = "zelafy.request.outcome";

    public const string ErrorCodeTag = "zelafy.error.code";

    // Uma fonte e um medidor para o processo todo. Ficam aqui, numa classe sem genéricos, porque o
    // comportamento de log existe uma vez por tipo de pedido e criaria um medidor para cada um.
    internal static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    internal static readonly Counter<long> Requests = Meter.CreateCounter<long>(
        RequestCountName,
        description: "Pedidos (comandos e consultas) tratados pelo pipeline.");

    internal static readonly Histogram<double> Duration = Meter.CreateHistogram<double>(
        RequestDurationName,
        unit: "ms",
        description: "Duração de cada pedido, do comportamento de log até o fim do handler.");
}
