using Microsoft.Extensions.Options;

namespace Zelafy.Api.Hosting;

/// <summary>
/// Quantos pedidos um mesmo endereço pode fazer em cada grupo de rotas (as de <c>/api/auth</c>, o envio de fotos, a procura de CEP e o envio de pedidos, propostas e pagamentos), na seção
/// <c>RateLimiting</c> (por exemplo, <c>RateLimiting__AuthCode__PermitLimit</c>). Os valores são ponto de partida,
/// não regra de negócio: ficam em configuração para serem ajustados por ambiente sem mexer no código. O limite por
/// celular (3 códigos por hora) continua existindo; este é a camada de fora, contra quem pede códigos para muitos
/// celulares do mesmo lugar.
/// </summary>
internal sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Pedir o código de login (<c>POST /api/auth/code</c>): a rota que dispara um SMS.</summary>
    public RateLimitRule AuthCode { get; set; } = new() { PermitLimit = 10, Window = TimeSpan.FromMinutes(15) };

    /// <summary>Confirmar o código (<c>POST /api/auth/code/verify</c>).</summary>
    public RateLimitRule AuthVerify { get; set; } = new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(15) };

    /// <summary>As demais rotas de <c>/api/auth</c>: renovar a sessão, sair e ler o usuário atual.</summary>
    public RateLimitRule AuthGeneral { get; set; } = new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) };

    /// <summary>Enviar uma foto: a de um documento (<c>PUT /api/marketplace/professional-profile/documents/{type}</c>, até 10 MB) ou a de perfil (<c>PUT /api/profile/photo</c>).</summary>
    public RateLimitRule DocumentUpload { get; set; } = new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(15) };

    /// <summary>Procurar o endereço de um CEP (<c>POST /api/marketplace/postal-code</c>): é aberta a todos e consulta serviços gratuitos de fora.</summary>
    public RateLimitRule PostalCode { get; set; } = new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(5) };

    /// <summary>Enviar um pedido de serviço, com até cinco fotos (<c>POST /api/marketplace/orders</c>), uma proposta (<c>POST /api/marketplace/professional/orders/{id}/proposals</c>) ou um pagamento (<c>POST /api/marketplace/orders/{id}/hires</c>).</summary>
    public RateLimitRule OrderSubmit { get; set; } = new() { PermitLimit = 20, Window = TimeSpan.FromMinutes(15) };
}

/// <summary>
/// O limite de um grupo de rotas, por endereço: até <see cref="PermitLimit"/> pedidos de uma vez, e em média no máximo
/// isso por <see cref="Window"/> (as fichas gastas voltam num ritmo constante e o balde se recompõe por inteiro nesse
/// tempo). Depois de uma rajada, quem espera ganha um pedido de volta a cada <c>Window / PermitLimit</c>.
/// </summary>
internal sealed class RateLimitRule
{
    /// <summary>O tamanho da rajada permitida e, em média, o máximo de pedidos por <see cref="Window"/>.</summary>
    public int PermitLimit { get; set; }

    /// <summary>O tempo em que os <see cref="PermitLimit"/> pedidos voltam por inteiro.</summary>
    public TimeSpan Window { get; set; }
}

internal sealed class RateLimitingOptionsValidator : IValidateOptions<RateLimitingOptions>
{
    internal const int MaximumPermitLimit = 100_000;

    internal static readonly TimeSpan MinimumWindow = TimeSpan.FromSeconds(1);

    internal static readonly TimeSpan MaximumWindow = TimeSpan.FromHours(24);

    public ValidateOptionsResult Validate(string? name, RateLimitingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        Check(failures, nameof(RateLimitingOptions.AuthCode), options.AuthCode);
        Check(failures, nameof(RateLimitingOptions.AuthVerify), options.AuthVerify);
        Check(failures, nameof(RateLimitingOptions.AuthGeneral), options.AuthGeneral);
        Check(failures, nameof(RateLimitingOptions.DocumentUpload), options.DocumentUpload);
        Check(failures, nameof(RateLimitingOptions.PostalCode), options.PostalCode);
        Check(failures, nameof(RateLimitingOptions.OrderSubmit), options.OrderSubmit);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void Check(List<string> failures, string rule, RateLimitRule? value)
    {
        var key = $"{RateLimitingOptions.SectionName}:{rule}";

        if (value is null)
        {
            failures.Add($"{key} não pode ficar vazia.");
            return;
        }

        if (value.PermitLimit is < 1 or > MaximumPermitLimit)
        {
            failures.Add($"{key}:PermitLimit deve ficar entre 1 e {MaximumPermitLimit}.");
        }

        if (value.Window < MinimumWindow || value.Window > MaximumWindow)
        {
            failures.Add($"{key}:Window deve ficar entre {MinimumWindow} e {MaximumWindow}.");
        }
    }
}
