using System.Reflection;
using Zelafy.Identity.Application;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.Payments;
using Zelafy.Persistence;
using Zelafy.PostalCodes;
using Zelafy.SharedKernel.Results;
using Zelafy.Storage;

namespace Zelafy.ArchTests;

internal static class Architecture
{
    // Todo assembly novo da solução entra aqui: as regras passam a valer para ele sem mudar os testes.
    public static readonly Assembly[] Assemblies =
    [
        typeof(Result).Assembly,
        typeof(Program).Assembly,
        typeof(PersistenceServiceCollectionExtensions).Assembly,
        typeof(StorageServiceCollectionExtensions).Assembly,
        typeof(PostalCodeServiceCollectionExtensions).Assembly,
        typeof(PaymentServiceCollectionExtensions).Assembly,
        typeof(User).Assembly,
        typeof(IdentityApplicationExtensions).Assembly,
        typeof(IdentityModuleExtensions).Assembly,
        typeof(ProfessionalProfile).Assembly,
        typeof(MarketplaceApplicationExtensions).Assembly,
        typeof(MarketplaceModuleExtensions).Assembly,
    ];
}
