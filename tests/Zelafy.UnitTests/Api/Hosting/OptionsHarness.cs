using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Zelafy.UnitTests.Api.Hosting;

/// <summary>O que os testes das opções validadas na partida têm em comum: montar a configuração e ler as falhas.</summary>
internal static class OptionsHarness
{
    public static IConfiguration ConfigurationOf(params (string Key, string Value)[] settings)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value)))
            .Build();

    /// <summary>As falhas de validação que a leitura das opções provoca (e falha o teste se a leitura não falhar).</summary>
    public static IReadOnlyList<string> FailuresOf<TOptions>(ServiceProvider provider)
        where TOptions : class
    {
        var act = () => provider.GetRequiredService<IOptions<TOptions>>().Value;

        return act.Should().Throw<OptionsValidationException>().Which.Failures.ToList();
    }
}
