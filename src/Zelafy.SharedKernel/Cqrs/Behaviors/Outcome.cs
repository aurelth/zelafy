namespace Zelafy.SharedKernel.Cqrs.Behaviors;

/// <summary>Como um pedido terminou, do ponto de vista do pipeline.</summary>
internal enum Outcome
{
    Success,
    Failure,
    Exception,
    Canceled,
}

internal static class OutcomeExtensions
{
    /// <summary>Texto estável usado nos logs, nas métricas e nos rastros.</summary>
    public static string Name(this Outcome outcome) => outcome switch
    {
        Outcome.Success => "success",
        Outcome.Failure => "failure",
        Outcome.Canceled => "canceled",
        _ => "exception",
    };
}
