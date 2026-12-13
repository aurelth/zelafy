using Xunit.Sdk;

namespace Zelafy.IntegrationTests;

internal static class Wait
{
    /// <summary>
    /// Espera uma condição ficar verdadeira. O log e o rastro de uma requisição são escritos no fim dela, às vezes
    /// um instante depois de o cliente já ter a resposta: o teste espera em vez de adivinhar um tempo fixo.
    /// </summary>
    public static async Task Until(Func<bool> condition, string description, int timeoutMilliseconds = 5_000)
    {
        var deadline = Environment.TickCount64 + timeoutMilliseconds;

        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
            {
                throw new XunitException($"Esperei {timeoutMilliseconds} ms e isto não aconteceu: {description}.");
            }

            await Task.Delay(20);
        }
    }
}
