using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.WaitingList;

/// <summary>A situação de uma pessoa em relação a uma cidade: se o Zelafy já a atende e se a pessoa está na lista de espera.</summary>
public sealed record GetWaitingListQuery(Guid UserId, int IbgeCode) : IQuery<WaitingListView>;

/// <summary>Põe a pessoa na lista de espera da cidade. Repetir não muda nada.</summary>
public sealed record JoinWaitingListCommand(Guid UserId, int IbgeCode) : ICommand<WaitingListView>;

public sealed record WaitingListView(int IbgeCode, string City, string State, bool Served, bool Joined);

internal sealed class GetWaitingListHandler(IMunicipalityDirectory municipalities, ICatalogRepository catalog, IWaitingListRepository waitingList)
    : IQueryHandler<GetWaitingListQuery, WaitingListView>
{
    public async Task<Result<WaitingListView>> Handle(GetWaitingListQuery query, CancellationToken cancellationToken)
    {
        if (municipalities.Find(query.IbgeCode) is not { } city)
        {
            return Result.Failure<WaitingListView>(MarketplaceErrors.CityNotFound);
        }

        var served = await catalog.IsServed(city.IbgeCode, cancellationToken);
        var joined = await waitingList.Contains(query.UserId, city.IbgeCode, cancellationToken);
        return new WaitingListView(city.IbgeCode, city.Name, city.State, served, joined);
    }
}

internal sealed class JoinWaitingListHandler(
    IMunicipalityDirectory municipalities,
    ICatalogRepository catalog,
    IWaitingListRepository waitingList,
    TimeProvider time) : ICommandHandler<JoinWaitingListCommand, WaitingListView>
{
    public async Task<Result<WaitingListView>> Handle(JoinWaitingListCommand command, CancellationToken cancellationToken)
    {
        if (municipalities.Find(command.IbgeCode) is not { } city)
        {
            return Result.Failure<WaitingListView>(MarketplaceErrors.CityNotFound);
        }

        if (await catalog.IsServed(city.IbgeCode, cancellationToken))
        {
            return Result.Failure<WaitingListView>(MarketplaceErrors.CityAlreadyOpen);
        }

        await waitingList.Add(new WaitingListEntry(command.UserId, city.IbgeCode, time.GetUtcNow()), cancellationToken);
        return new WaitingListView(city.IbgeCode, city.Name, city.State, Served: false, Joined: true);
    }
}
