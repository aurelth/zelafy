using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Zelafy.Payments;

/// <summary>Quem recebe os pagamentos, na seção "Payments".</summary>
internal sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    public const string SimulatedProvider = "Simulated";

    /// <summary>
    /// Vazio (nenhum provedor: não dá para contratar, o resto funciona) ou "Simulated" (de mentira, em memória; só nos
    /// ambientes de desenvolvimento).
    /// </summary>
    public string Provider { get; set; } = string.Empty;
}

/// <summary>
/// O pagamento de mentira contrata sem dinheiro: a lista é dos ambientes que o aceitam, e não dos que o recusam, para um
/// ambiente novo ou com o nome trocado ficar fechado.
/// </summary>
internal sealed class PaymentOptionsValidator(IHostEnvironment environment) : IValidateOptions<PaymentOptions>
{
    internal static readonly IReadOnlyList<string> SimulatedEnvironments = ["Dev", "Development", "Testing"];

    public ValidateOptionsResult Validate(string? name, PaymentOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Provider.Length == 0)
        {
            return ValidateOptionsResult.Success;
        }

        if (!IsSimulated(options.Provider))
        {
            return ValidateOptionsResult.Fail(
                $"{PaymentOptions.SectionName}:Provider não conhece '{options.Provider}'. Valores aceitos: vazio ou '{PaymentOptions.SimulatedProvider}'.");
        }

        return SimulatedEnvironments.Any(environment.IsEnvironment)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{PaymentOptions.SectionName}:Provider '{PaymentOptions.SimulatedProvider}' contrata sem cobrar e não é permitido no ambiente "
                + $"'{environment.EnvironmentName}'. Ambientes aceitos: {string.Join(", ", SimulatedEnvironments)}.");
    }

    internal static bool IsSimulated(string provider)
        => string.Equals(provider, PaymentOptions.SimulatedProvider, StringComparison.OrdinalIgnoreCase);
}
