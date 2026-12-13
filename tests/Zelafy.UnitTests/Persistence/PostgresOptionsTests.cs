using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.Persistence;

namespace Zelafy.UnitTests.Persistence;

public class PostgresOptionsTests
{
    [Fact]
    public void ValidConfiguration_IsAcceptedWithTheDefaultTimeout()
    {
        var options = Resolve(PersistenceSetup.ValidConnectionString);

        options.ConnectionString.Should().Be(PersistenceSetup.ValidConnectionString);
        options.ReadinessTimeout.Should().Be(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void TheReadinessTimeout_CanBeConfigured()
    {
        var options = Resolve(PersistenceSetup.ValidConnectionString, "00:00:05");

        options.ReadinessTimeout.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("00:00:00.100")]
    [InlineData("00:00:30")]
    public void TheTimeoutLimits_AreAccepted(string timeout)
    {
        var act = () => Resolve(PersistenceSetup.ValidConnectionString, timeout);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingConnectionString_FailsAndSaysHowToSetIt(string? connectionString)
    {
        var failures = FailuresOf(connectionString);

        failures.Should().ContainSingle().Which.Should().Contain("Postgres__ConnectionString");
    }

    [Fact]
    public void ConnectionStringWithoutAHost_Fails()
    {
        var failures = FailuresOf($"Database=zelafy;Username=app;Password={PersistenceSetup.Password}");

        failures.Should().ContainSingle().Which.Should().Contain("Host");
    }

    [Fact]
    public void ConnectionStringWithoutADatabase_Fails()
    {
        var failures = FailuresOf($"Host=db.internal;Username=app;Password={PersistenceSetup.Password}");

        failures.Should().ContainSingle().Which.Should().Contain("Database");
    }

    [Fact]
    public void GarbageConnectionString_FailsWithoutEchoingIt()
    {
        var garbage = $"isto-nao-e-uma-cadeia;Password={PersistenceSetup.Password}";

        var failures = FailuresOf(garbage);

        failures.Should().ContainSingle().Which.Should().Contain("não é uma cadeia de conexão válida");
        failures.Should().NotContain(failure => failure.Contains("isto-nao-e-uma-cadeia", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("00:00:00.099")]
    [InlineData("00:00:30.001")]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    public void TimeoutOutsideTheLimits_Fails(string timeout)
    {
        var failures = FailuresOf(PersistenceSetup.ValidConnectionString, timeout);

        failures.Should().ContainSingle().Which.Should().Contain("ReadinessTimeout");
    }

    [Fact]
    public void EveryFailureIsReportedAtOnce()
    {
        var failures = FailuresOf($"Username=app;Password={PersistenceSetup.Password}", "00:00:31");

        failures.Should().HaveCount(3);
    }

    [Theory]
    [InlineData($"isto-nao-e-uma-cadeia;Password={PersistenceSetup.Password}")]
    [InlineData($"Username=app;Password={PersistenceSetup.Password}")]
    public void NoFailureMessage_EverRepeatsThePassword(string connectionString)
    {
        var act = () => Resolve(connectionString, "00:00:31");

        var exception = act.Should().Throw<OptionsValidationException>().Which;
        exception.Message.Should().NotContain(PersistenceSetup.Password);
        exception.Failures.Should().NotContain(failure => failure.Contains(PersistenceSetup.Password, StringComparison.Ordinal));
    }

    private static PostgresOptions Resolve(string? connectionString, string? readinessTimeout = null)
    {
        using var provider = PersistenceSetup.Provider(PersistenceSetup.Services(connectionString, readinessTimeout));

        return provider.GetRequiredService<IOptions<PostgresOptions>>().Value;
    }

    private static IReadOnlyList<string> FailuresOf(string? connectionString, string? readinessTimeout = null)
    {
        var act = () => Resolve(connectionString, readinessTimeout);

        return [.. act.Should().Throw<OptionsValidationException>().Which.Failures];
    }
}
