using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Notices;

internal sealed class VerificationNoticeDispatcher(
    IVerificationNoticeRepository notices,
    IProfessionalProfileRepository profiles,
    IUserTextMessages messages,
    TimeProvider time,
    ILogger<VerificationNoticeDispatcher> logger) : IVerificationNoticeDispatcher
{
    /// <summary>Quantos avisos uma chamada olha: o que passar disso fica para a próxima.</summary>
    internal const int BatchSize = 20;

    public async Task<int> DispatchDue(CancellationToken cancellationToken)
    {
        var sent = 0;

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

    private async Task<bool> Dispatch(VerificationNotice notice, CancellationToken cancellationToken)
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

        var profile = await profiles.Find(notice.UserId, cancellationToken);
        if (!StillApplies(profile, notice.Kind))
        {
            // A situação mudou desde a decisão (a pessoa já mandou os documentos de novo, por exemplo): um SMS velho confundiria.
            await notices.GiveUp(notice.Id, now, cancellationToken);
            MarketplaceLog.NoticeNoLongerApplies(logger, notice.Kind.ToString());
            return false;
        }

        var sent = await Send(notice, cancellationToken);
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
            MarketplaceLog.NoticeWillBeRetried(logger, notice.Kind.ToString(), notice.Attempts, VerificationNotice.MaxAttempts);
        }

        return false;
    }

    private async Task<bool> Send(VerificationNotice notice, CancellationToken cancellationToken)
    {
        Result result;
        try
        {
            result = await messages.Send(notice.UserId, VerificationNoticeTexts.For(notice.Kind), cancellationToken);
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

    /// <summary>Se o cadastro ainda está como estava quando o aviso nasceu (o aprovado fica aprovado; o ajuste, até a pessoa mandar de novo).</summary>
    private static bool StillApplies(ProfessionalProfile? profile, VerificationNoticeKind kind) => kind switch
    {
        VerificationNoticeKind.Approved => profile?.Status == VerificationStatus.Approved,
        VerificationNoticeKind.NeedsAdjustment => profile?.Status == VerificationStatus.NeedsAdjustment,
        _ => false,
    };
}
