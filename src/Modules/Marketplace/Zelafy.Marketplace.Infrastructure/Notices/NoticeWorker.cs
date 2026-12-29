using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Notices;

namespace Zelafy.Marketplace.Infrastructure.Notices;

/// <summary>
/// A rotina que manda os avisos por SMS: a cada <see cref="NoticeDispatchOptions.PollInterval"/> pede ao
/// <see cref="INoticeDispatcher"/> que envie o que está na hora.
/// </summary>
internal sealed class NoticeWorker(IServiceScopeFactory scopes, IOptions<NoticeDispatchOptions> options, ILogger<NoticeWorker> logger)
    : PollingWorker(scopes, options.Value.PollInterval)
{
    protected override Task Round(IServiceProvider services, CancellationToken cancellationToken)
        => services.GetRequiredService<INoticeDispatcher>().DispatchDue(cancellationToken);

    protected override void OnDisabled() => NoticeLog.Disabled(logger);

    protected override void OnFailed(string exceptionType) => NoticeLog.RoundFailed(logger, exceptionType);
}
