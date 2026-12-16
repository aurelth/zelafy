using Microsoft.EntityFrameworkCore;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>
/// Abre um contexto do módulo sobre a conexão do escopo e, quando há, dentro da transação do comando: é assim que o
/// que o Marketplace grava confirma ou desfaz junto com o que o Identity grava no mesmo pedido, sem transação
/// distribuída. O contexto é de uma operação só; quem o recebe o descarta, e isso não fecha a conexão do escopo.
/// </summary>
internal sealed class MarketplaceDb(IDbSession session)
{
    public async Task<MarketplaceDbContext> Open(CancellationToken cancellationToken)
    {
        var connection = await session.GetOpenConnection(cancellationToken);
        var context = new MarketplaceDbContext(MarketplaceDbOptions.For(connection));

        if (session.Transaction is not null)
        {
            await context.Database.UseTransactionAsync(session.Transaction, cancellationToken);
        }

        return context;
    }
}
