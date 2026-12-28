using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Proposals;

/// <summary>O que um profissional verificado alcança: os serviços que faz e as cidades (código do IBGE) que atende.</summary>
internal sealed record ProfessionalReach(Guid ProfessionalId, IReadOnlyList<string> Services, IReadOnlyList<int> Cities)
{
    /// <summary>Se o pedido é para ele. O dele próprio não é: ninguém propõe a si mesmo.</summary>
    public bool Covers(Order order)
        => order.ClientId != ProfessionalId && Services.Contains(order.ServiceCode) && Cities.Contains(order.Address.IbgeCode);
}

internal static class ProfessionalReaches
{
    /// <summary>O alcance do profissional, ou <see cref="MarketplaceErrors.ProfessionalNotVerified"/> se o cadastro não está aprovado.</summary>
    public static async Task<Result<ProfessionalReach>> ReachOf(
        this IProfessionalProfileRepository profiles,
        ICatalogRepository catalog,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (await profiles.Find(userId, cancellationToken) is not { Status: VerificationStatus.Approved } profile)
        {
            return MarketplaceErrors.ProfessionalNotVerified;
        }

        // Um serviço ou uma cidade desligados no painel param os pedidos novos, não os que já estão abertos.
        var cities = await catalog.LoadCities(cancellationToken);
        return new ProfessionalReach(
            userId,
            profile.Services,
            [.. cities.Where(city => profile.Cities.Contains(city.Code)).Select(city => city.IbgeCode)]);
    }
}
