namespace Zelafy.SharedKernel.Persistence;

/// <summary>
/// Leva o schema de um módulo à versão do código. Cada módulo com banco registra o seu; quem decide se as
/// migrations rodam na partida do processo é a persistência (configuração <c>Postgres:MigrateOnStart</c>).
/// </summary>
public interface IModuleMigrator
{
    /// <summary>O nome do módulo, para o log.</summary>
    string Module { get; }

    Task Migrate(CancellationToken cancellationToken);
}
