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
}
