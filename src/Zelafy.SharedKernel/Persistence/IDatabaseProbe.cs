namespace Zelafy.SharedKernel.Persistence;

/// <summary>Pergunta ao banco se ele responde. Alimenta a checagem de prontidão da API.</summary>
public interface IDatabaseProbe
{
    /// <summary>
    /// Verdadeiro se o banco respondeu dentro do prazo; falso se não respondeu, sem dizer por quê (o motivo vai
    /// para o log, nunca para quem pergunta). Só relança o cancelamento pedido por quem chamou.
    /// </summary>
    Task<bool> IsReachable(CancellationToken cancellationToken);
}
