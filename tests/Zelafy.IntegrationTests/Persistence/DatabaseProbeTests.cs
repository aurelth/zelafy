using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.IntegrationTests.Persistence;

public sealed class DatabaseProbeTests(PersistenceDatabase fixture) : IClassFixture<PersistenceDatabase>
{
    [Fact]
    public async Task WhenTheDatabaseResponds_ItIsReachable()
    {
        await using var host = PersistenceHost.For(fixture.Database.ConnectionString);

        (await host.Probe.IsReachable(CancellationToken.None)).Should().BeTrue();
        host.Logs.Records.Should().NotContain(record => record.EventId == 3003);
    }

    [Fact]
    public async Task WhenNobodyListens_ItIsNotReachableAndTheReasonGoesToTheLog()
    {
        await using var host = PersistenceHost.For(PersistenceHost.UnreachableConnectionString);

        (await host.Probe.IsReachable(CancellationToken.None)).Should().BeFalse();

        var warning = host.Logs.Records.Should().ContainSingle(record => record.EventId == 3003).Which;
        warning.Level.Should().Be(LogLevel.Warning);
        warning.Exception.Should().NotBeNull("o motivo da falha fica no log, não na resposta");
    }

    [Fact]
    public async Task WhenTheDatabaseIsDown_NoLogEverContainsThePassword()
    {
        await using var host = PersistenceHost.For(PersistenceHost.UnreachableConnectionString);
        await using (var scope = host.CreateScope())
        {
            var begin = () => scope.ServiceProvider.GetRequiredService<IAtomicWork>().Begin(CancellationToken.None);
            await begin.Should().ThrowAsync<Exception>();
        }

        await host.Probe.IsReachable(CancellationToken.None);

        host.Logs.Records.Should().NotBeEmpty("sem entradas a conferência não provaria nada");
        host.Logs.Records.Should().NotContain(
            record => record.Everything.Contains(PersistenceHost.UnreachablePassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task WhenTheServerNeverAnswers_ItGivesUpAtTheConfiguredTimeout()
    {
        using var server = new SilentServer();
        await using var host = PersistenceHost.For(server.ConnectionString, readinessTimeout: "00:00:00.500");
        var clock = Stopwatch.StartNew();

        var reachable = await host.Probe.IsReachable(CancellationToken.None);

        reachable.Should().BeFalse();
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(8), "o prazo da checagem vale mais que o do driver (15 s)");
        host.Logs.Records.Should().ContainSingle(record => record.EventId == 3003);
    }

    [Fact]
    public async Task WhenTheCallerGivesUp_TheCancellationIsRelayedAndNothingIsLoggedAsAFailure()
    {
        using var server = new SilentServer();
        await using var host = PersistenceHost.For(server.ConnectionString, readinessTimeout: "00:00:30");
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var act = () => host.Probe.IsReachable(caller.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        host.Logs.Records.Should().NotContain(record => record.EventId == 3003, "quem perguntou foi embora; o banco não falhou");
    }

    [Fact]
    public async Task WhileATransactionIsOpen_TheProbeAnswersAndDoesNotDisturbIt()
    {
        await using var host = PersistenceHost.For(fixture.Database.ConnectionString);
        await using var scope = host.CreateScope();
        var work = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
        var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
        await work.Begin(CancellationToken.None);

        (await host.Probe.IsReachable(CancellationToken.None)).Should().BeTrue();

        session.Transaction.Should().NotBeNull();
        await work.Commit(CancellationToken.None);
    }
}
