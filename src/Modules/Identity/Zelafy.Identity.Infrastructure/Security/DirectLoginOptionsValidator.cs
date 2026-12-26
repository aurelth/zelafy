using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;

namespace Zelafy.Identity.Infrastructure.Security;

/// <summary>
/// Entrar sem código só existe nos ambientes de desenvolvimento. A lista é do que se aceita, e não do que se recusa:
/// um ambiente novo ou com o nome trocado fica fechado até alguém decidir o contrário aqui.
/// </summary>
internal sealed class DirectLoginOptionsValidator(IHostEnvironment environment) : IValidateOptions<DirectLoginOptions>
{
    /// <summary>"Dev" é o servidor de desenvolvimento, "Development" é o computador de quem programa e "Testing" são os testes.</summary>
    internal static readonly IReadOnlyList<string> AllowedEnvironments = ["Dev", "Development", "Testing"];

    public ValidateOptionsResult Validate(string? name, DirectLoginOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return !options.Enabled || AllowedEnvironments.Any(environment.IsEnvironment)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{DirectLoginOptions.SectionName}:Enabled deixa entrar sem código e não é permitido no ambiente "
                + $"'{environment.EnvironmentName}'. Ambientes aceitos: {string.Join(", ", AllowedEnvironments)}.");
    }
}
