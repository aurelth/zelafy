using Microsoft.Extensions.Options;

namespace Zelafy.Marketplace.Infrastructure.Notices;

/// <summary>
/// Como a rotina que manda os avisos por SMS trabalha, na seção "Marketplace:Notices". O provedor de SMS é o
/// do Identity (<c>Identity:Otp:Sender</c>).
/// </summary>
internal sealed class NoticeDispatchOptions
{
    public const string SectionName = "Marketplace:Notices";

    public static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(1);

    public static readonly TimeSpan MaximumInterval = TimeSpan.FromHours(1);

    /// <summary>
    /// De quanto em quanto tempo a rotina olha os avisos pendentes: é o atraso máximo do primeiro SMS depois da decisão, ou de a cidade ser ligada.
    /// Zero desliga a rotina (os avisos continuam sendo criados e esperam).
    /// </summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(15);
}

internal sealed class NoticeDispatchOptionsValidator : IValidateOptions<NoticeDispatchOptions>
{
    public ValidateOptionsResult Validate(string? name, NoticeDispatchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var interval = options.PollInterval;
        return interval == TimeSpan.Zero || (interval >= NoticeDispatchOptions.MinimumInterval && interval <= NoticeDispatchOptions.MaximumInterval)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{NoticeDispatchOptions.SectionName}:PollInterval deve ser zero (rotina desligada) ou ficar entre "
                + $"{NoticeDispatchOptions.MinimumInterval.TotalSeconds:0} segundo e {NoticeDispatchOptions.MaximumInterval.TotalHours:0} hora.");
    }
}
