using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>A API com um banco que responde: o servidor dos testes (o mesmo da persistência).</summary>
public sealed class ReachableDatabaseApiFactory : ApiFactory, IAsyncLifetime
{
    private string _connectionString = UnusedConnectionString;

    protected override string PostgresConnectionString => _connectionString;

    public async Task InitializeAsync() => _connectionString = await PostgresServer.AdministratorConnectionString();

    // O host se desfaz no Dispose herdado; não há banco próprio para apagar.
    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;
}

/// <summary>A API com um banco que não existe: ninguém escuta na porta.</summary>
public sealed class UnreachableDatabaseApiFactory : ApiFactory
{
    protected override string PostgresConnectionString => PersistenceHost.UnreachableConnectionString;
}

public sealed class ReadinessTests(ReachableDatabaseApiFactory reachable, UnreachableDatabaseApiFactory unreachable)
    : IClassFixture<ReachableDatabaseApiFactory>, IClassFixture<UnreachableDatabaseApiFactory>
{
    [Fact]
    public async Task Ready_WhenTheDatabaseResponds_IsOkAndNotCached()
    {
        var response = await reachable.CreateClient().GetAs("/healthz/ready", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/plain");
        (await response.Content.ReadAsStringAsync()).Should().Be("ready");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task Ready_WhenTheDatabaseIsDown_IsUnavailableWithAFixedBody()
    {
        var response = await unreachable.CreateClient().GetAs("/healthz/ready", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/plain");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Be("unavailable", "o motivo da falha vai para o log, nunca para quem pergunta");
    }

    [Fact]
    public async Task Ready_WhenTheDatabaseIsDown_LogsTheReasonWithoutThePassword()
    {
        await unreachable.CreateClient().GetAs("/healthz/ready", TestClient.NewId());

        await Wait.Until(
            () => unreachable.Logs.Events.Any(logEvent => logEvent.Source() == "Zelafy.Persistence.DatabaseProbe"),
            "o aviso de que o banco não respondeu aparecer");
        var warning = unreachable.Logs.Events.First(logEvent => logEvent.Source() == "Zelafy.Persistence.DatabaseProbe");
        warning.Exception.Should().NotBeNull();
        unreachable.Logs.Events.Should().NotContain(
            logEvent => logEvent.Json().Contains(PersistenceHost.UnreachablePassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Healthz_StaysOk_WhenTheDatabaseIsDown()
    {
        var response = await unreachable.CreateClient().GetAs("/healthz", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.OK, "o processo está vivo; só a prontidão depende do banco");
        (await response.Content.ReadAsStringAsync()).Should().Be("ok");
    }
}
