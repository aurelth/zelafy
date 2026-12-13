using Microsoft.Extensions.Options;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>A API sem a cadeia de conexão: configuração inválida derruba a partida.</summary>
public sealed class MissingConnectionStringApiFactory : ApiFactory
{
    protected override string PostgresConnectionString => string.Empty;
}

public class StartupConfigurationTests
{
    [Fact]
    public void TheApi_RefusesToStartWithoutAConnectionString_AndSaysHowToSetIt()
    {
        using var factory = new MissingConnectionStringApiFactory();

        var act = () => factory.CreateClient();

        var failure = act.Should().Throw<OptionsValidationException>().Which;
        failure.Failures.Should().ContainSingle().Which.Should().Contain("Postgres__ConnectionString");
    }
}
