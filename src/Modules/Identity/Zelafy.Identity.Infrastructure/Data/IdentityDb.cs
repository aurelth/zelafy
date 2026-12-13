using Microsoft.EntityFrameworkCore;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Identity.Infrastructure.Data;

/// <summary>
/// Abre um contexto do módulo sobre a conexão do escopo e, quando há, dentro da transação do comando: é assim que o
/// que o Identity grava confirma ou desfaz junto com o resto do pedido, sem transação distribuída. O contexto é de
/// uma operação só; quem o recebe o descarta, e isso não fecha a conexão do escopo.
/// </summary>
internal sealed class IdentityDb(IDbSession session)
{
    public async Task<IdentityDbContext> Open(CancellationToken cancellationToken)
    {
        var connection = await session.GetOpenConnection(cancellationToken);
        var context = new IdentityDbContext(IdentityDbOptions.For(connection));

        if (session.Transaction is not null)
        {
            await context.Database.UseTransactionAsync(session.Transaction, cancellationToken);
        }

        return context;
    }
}
