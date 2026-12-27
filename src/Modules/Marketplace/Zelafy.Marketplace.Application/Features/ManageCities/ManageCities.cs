using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.ManageCities;

/// <summary>Põe um município do IBGE na lista de cidades, desligado.</summary>
public sealed record AddCityCommand(int IbgeCode) : ICommand<AdminCatalogView>;

/// <summary>Liga ou desliga a cidade.</summary>
public sealed record SetCityActiveCommand(string Code, bool Active) : ICommand<AdminCatalogView>;

internal sealed class AddCityHandler(ICatalogRepository repository, IMunicipalityDirectory directory) : ICommandHandler<AddCityCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(AddCityCommand command, CancellationToken cancellationToken)
        => repository.Change(
            async () =>
            {
                if (directory.Find(command.IbgeCode) is not { } municipality)
                {
                    return Result.Failure(MarketplaceErrors.InvalidMunicipality);
                }

                var added = ServedCity.Add(municipality, await repository.LoadCities(cancellationToken));
                if (added.IsSuccess)
                {
                    await repository.AddCity(added.Value, cancellationToken);
                }

                return added;
            },
            cancellationToken);
}

internal sealed class SetCityActiveHandler(ICatalogRepository repository) : ICommandHandler<SetCityActiveCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(SetCityActiveCommand command, CancellationToken cancellationToken)
        => repository.Change(
            async () =>
            {
                var city = (await repository.LoadCities(cancellationToken)).SingleOrDefault(candidate => candidate.Code == command.Code);
                if (city is null)
                {
                    return Result.Failure(MarketplaceErrors.CityNotFound);
                }

                city.SetActive(command.Active);
                await repository.UpdateCity(city, cancellationToken);
                return Result.Success();
            },
            cancellationToken);
}
