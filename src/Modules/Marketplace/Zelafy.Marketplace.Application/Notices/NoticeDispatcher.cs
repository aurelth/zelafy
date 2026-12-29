using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Notices;

internal sealed class NoticeDispatcher(
    INoticeRepository notices,
    IProfessionalProfileRepository profiles,
    IWaitingListRepository waitingList,
    ICatalogRepository catalog,
    IMunicipalityDirectory municipalities,
    IProposalRepository proposals,
    IHireRepository hires,
    IUserTextMessages messages,
    TimeProvider time,
    ILogger<NoticeDispatcher> logger) : INoticeDispatcher
{
    /// <summary>Quantos avisos uma chamada olha: o que passar disso fica para a próxima.</summary>
    internal const int BatchSize = 20;

    public async Task<int> DispatchDue(CancellationToken cancellationToken)
    {
        var sent = 0;

        // Quem esperava por uma cidade ligada desde a última rodada (ou antes de este aviso existir) ganha o aviso agora.
        await waitingList.CallOpenCities(time.GetUtcNow(), cancellationToken);

        foreach (var notice in await notices.ListDue(time.GetUtcNow(), BatchSize, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (await Dispatch(notice, cancellationToken))
            {
                sent++;
            }
        }

        return sent;
    }

    private async Task<bool> Dispatch(Notice notice, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();

        if (notice.IsOutOfAttempts)
        {
            // Sobrou de uma queda no meio da última tentativa: nada mais a fazer além de encerrar.
            await notices.GiveUp(notice.Id, now, cancellationToken);
            MarketplaceLog.NoticeGivenUp(logger, notice.Kind.ToString(), notice.Attempts);
            return false;
        }

        // A tentativa é reservada ANTES do envio: dois processos nunca mandam o mesmo SMS, e uma queda no meio deixa a
        // tentativa gasta em vez de gerar um SMS repetido sem limite.
        if (!await notices.TryStartAttempt(notice, now, cancellationToken))
        {
            return false;
        }

        if (await TextOf(notice, cancellationToken) is not { } text)
        {
            // O que o aviso conta mudou (a pessoa já mandou os documentos de novo, por exemplo): um SMS velho confundiria.
            await notices.GiveUp(notice.Id, now, cancellationToken);
            if (notice.IbgeCode is { } closedCity)
            {
                // A cidade foi desligada antes de o SMS sair: a pessoa volta a esperar por ela.
                await waitingList.Add(new WaitingListEntry(notice.UserId, closedCity, notice.CreatedAt), cancellationToken);
            }

            MarketplaceLog.NoticeNoLongerApplies(logger, notice.Kind.ToString());
            return false;
        }

        var sent = await Send(notice.UserId, text, cancellationToken);
        if (sent)
        {
            await notices.MarkSent(notice.Id, time.GetUtcNow(), cancellationToken);
            MarketplaceLog.NoticeSent(logger, notice.Kind.ToString(), notice.Attempts);
            return true;
        }

        if (notice.IsOutOfAttempts)
        {
            await notices.GiveUp(notice.Id, time.GetUtcNow(), cancellationToken);
            MarketplaceLog.NoticeGivenUp(logger, notice.Kind.ToString(), notice.Attempts);
        }
        else
        {
            MarketplaceLog.NoticeWillBeRetried(logger, notice.Kind.ToString(), notice.Attempts, Notice.MaxAttempts);
        }

        return false;
    }

    private async Task<bool> Send(Guid userId, string text, CancellationToken cancellationToken)
    {
        Result result;
        try
        {
            result = await messages.Send(userId, text, cancellationToken);
        }
#pragma warning disable CA1031 // Um aviso que quebra não pode impedir os outros: ele é repetido, e depois desistido, como qualquer falha.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            MarketplaceLog.NoticeSendThrew(logger, exception.GetType().Name);
            return false;
        }

        return result.IsSuccess;
    }

    /// <summary>O texto do aviso, ou nulo se o que ele conta não vale mais.</summary>
    private async Task<string?> TextOf(Notice notice, CancellationToken cancellationToken)
    {
        if (notice.IbgeCode is { } ibgeCode)
        {
            return municipalities.Find(ibgeCode) is { } city && await catalog.IsServed(ibgeCode, cancellationToken)
                ? NoticeTexts.CityOpened(city.Name)
                : null;
        }

        if (notice.OrderId is { } orderId)
        {
            return await TextOfOrder(notice, orderId, cancellationToken);
        }

        var profile = await profiles.Find(notice.UserId, cancellationToken);
        return StillApplies(profile, notice.Kind) ? NoticeTexts.For(notice.Kind) : null;
    }

    private async Task<string?> TextOfOrder(Notice notice, Guid orderId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var order = await proposals.FindOrder(orderId, cancellationToken);
        return notice.Kind switch
        {
            NoticeKind.NewOrder when order?.TakesProposals(now) == true
                => NoticeTexts.NewOrder(order.Address.City, order.CategoryName, order.ServiceName),

            // Retirada antes de o SMS sair: não há o que comparar.
            NoticeKind.FirstProposal when order?.Status == OrderStatus.Open && (await proposals.ListOffered([orderId], now, cancellationToken)).Count > 0
                => NoticeTexts.FirstProposal(order.CategoryName),

            NoticeKind.Hired or NoticeKind.ClientCancelled or NoticeKind.ProCancelled when order is not null
                => TextOfHire(notice, order, await hires.FindLatest(orderId, cancellationToken)),
            _ => null,
        };
    }

    /// <summary>O texto de uma contratação, ou nulo se ela já não está como estava: foi desfeita antes de o SMS sair, ou veio outra.</summary>
    private static string? TextOfHire(Notice notice, Order order, Hire? hire) => (notice.Kind, hire) switch
    {
        (NoticeKind.Hired, { Status: HireStatus.Paid }) when hire.ProfessionalId == notice.UserId
            => NoticeTexts.Hired(order.CategoryName, order.ServiceName, hire.Date, hire.Period),
        (NoticeKind.ClientCancelled, { CancelledBy: HireParty.Client }) when hire.ProfessionalId == notice.UserId
            => NoticeTexts.ClientCancelled(order.CategoryName, order.ServiceName, hire.Date),
        (NoticeKind.ProCancelled, { CancelledBy: HireParty.Professional }) => NoticeTexts.ProCancelled(hire.Date),
        _ => null,
    };

    /// <summary>Se o cadastro ainda está como estava quando o aviso nasceu (o aprovado fica aprovado; o ajuste, até a pessoa mandar de novo).</summary>
    private static bool StillApplies(ProfessionalProfile? profile, NoticeKind kind) => kind switch
    {
        NoticeKind.Approved => profile?.Status == VerificationStatus.Approved,
        NoticeKind.NeedsAdjustment => profile?.Status == VerificationStatus.NeedsAdjustment,
        _ => false,
    };
}
