using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Catalog;

/// <summary>
/// O caminho de todo comando do catálogo: esperar a vez, mudar, gravar e devolver o catálogo como ficou. Uma falha não
/// grava nada (e a transação do pipeline desfaz o que tiver sido gravado antes dela).
/// </summary>
internal static class CatalogChanges
{
    /// <summary>Muda as categorias e os serviços.</summary>
    public static Task<Result<AdminCatalogView>> ChangeServices(
        this ICatalogRepository repository,
        Func<ServiceCatalog, Result> change,
        CancellationToken cancellationToken)
        => repository.Change(
            async () =>
            {
                var catalog = await repository.LoadServices(cancellationToken);
                var changed = change(catalog);
                if (changed.IsSuccess)
                {
                    await repository.Save(catalog, cancellationToken);
                }

                return changed;
            },
            cancellationToken);

    /// <summary>Qualquer mudança do catálogo: <paramref name="change"/> roda com a vez garantida.</summary>
    public static async Task<Result<AdminCatalogView>> Change(
        this ICatalogRepository repository,
        Func<Task<Result>> change,
        CancellationToken cancellationToken)
    {
        await repository.Lock(cancellationToken);

        var changed = await change();
        return changed.IsFailure
            ? Result.Failure<AdminCatalogView>(changed.Error)
            : await repository.LoadAdminView(cancellationToken);
    }
}
