namespace Zelafy.SharedKernel.Persistence;

/// <summary>
/// Uma transação de banco compartilhada entre os módulos, sem transação distribuída.
/// O pipeline dos comandos a abre antes do handler e a fecha depois; os módulos usam a mesma conexão.
/// </summary>
public interface IAtomicWork
{
    /// <summary>
    /// Abre a transação. Se já houver uma aberta, lança <see cref="InvalidOperationException"/>
    /// (falha rápida: um comando não despacha outro comando dentro da própria transação).
    /// </summary>
    Task Begin(CancellationToken cancellationToken);

    /// <summary>Torna permanente tudo o que foi feito desde o <see cref="Begin"/>.</summary>
    Task Commit(CancellationToken cancellationToken);

    /// <summary>
    /// Descarta o que foi feito desde o <see cref="Begin"/>. É chamado em caminhos de erro, então não lança
    /// exceção quando não há transação aberta ou quando ela já falhou.
    /// </summary>
    Task Rollback(CancellationToken cancellationToken);
}
