using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Domain.Hires;

namespace Zelafy.Marketplace.Application;

/// <summary>As regras da contratação que mudam por ambiente, na seção "Marketplace:Hiring".</summary>
public sealed class HiringOptions
{
    public const string SectionName = "Marketplace:Hiring";

    /// <summary>
    /// A taxa do Zelafy em pontos-base (100 são 1%). O valor não fica no repositório: vem só do ambiente. Sem ele não dá
    /// para contratar, e o profissional não vê a conta de quanto recebe.
    /// </summary>
    public int? FeeBasisPoints { get; set; }

    /// <summary>De quanto em quanto tempo a rotina confere os pagamentos e pede as devoluções. Zero a desliga.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);
}

internal sealed class HiringOptionsValidator : IValidateOptions<HiringOptions>
{
    internal static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(1);

    internal static readonly TimeSpan MaximumInterval = TimeSpan.FromHours(1);

    public ValidateOptionsResult Validate(string? name, HiringOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        if (options.FeeBasisPoints is < 0 or > HireFee.MaxBasisPoints)
        {
            failures.Add($"{HiringOptions.SectionName}:FeeBasisPoints deve ficar entre 0 e {HireFee.MaxBasisPoints}, ou vazio.");
        }

        if (options.PollInterval != TimeSpan.Zero && (options.PollInterval < MinimumInterval || options.PollInterval > MaximumInterval))
        {
            failures.Add($"{HiringOptions.SectionName}:PollInterval deve ser zero (desligada) ou ficar entre {MinimumInterval} e {MaximumInterval}.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
