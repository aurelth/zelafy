namespace Zelafy.IntegrationTests.Identity;

/// <summary>Dispara várias requisições ao mesmo tempo, soltas por uma única largada, para os testes de corrida.</summary>
internal static class ConcurrentRequests
{
    public static async Task<T[]> InParallel<T>(int count, Func<int, Task<T>> action)
    {
        using var gate = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, count)
            .Select(index => Task.Run(
                async () =>
                {
                    gate.Wait();
                    return await action(index);
                }))
            .ToArray();
        gate.Set();
        return await Task.WhenAll(tasks);
    }
}
