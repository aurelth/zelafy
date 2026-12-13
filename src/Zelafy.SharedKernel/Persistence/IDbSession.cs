using System.Data.Common;

namespace Zelafy.SharedKernel.Persistence;

/// <summary>
/// A conexão de banco do escopo (uma requisição ou um job): a mesma que a transação do <see cref="IAtomicWork"/>
/// usa. Handlers e repositórios de todos os módulos pegam a conexão aqui, por isso uma gravação que passa por dois
/// módulos acontece na mesma transação, sem transação distribuída.
/// </summary>
public interface IDbSession
{
    /// <summary>
    /// A transação aberta pelo <see cref="IAtomicWork.Begin"/>, ou nulo fora dela (consultas). Quem escreve precisa
    /// usá-la: um contexto do EF Core que não participa dela e tenta abrir uma transação própria na mesma conexão
    /// é recusado pelo driver, porque a conexão só aceita uma transação por vez.
    /// </summary>
    DbTransaction? Transaction { get; }

    /// <summary>
    /// A conexão aberta do escopo. Abre na primeira chamada e o escopo a fecha: quem recebe nunca a fecha nem a
    /// guarda além do escopo.
    /// </summary>
    ValueTask<DbConnection> GetOpenConnection(CancellationToken cancellationToken);
}
