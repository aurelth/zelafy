using Testcontainers.PostgreSql;

namespace Zelafy.TestSupport;

/// <summary>
/// O servidor PostgreSQL dos testes de integração, um por execução de testes. Há dois jeitos de ter um, e o
/// ambiente escolhe: a variável <c>ZELAFY_TEST_POSTGRES</c> com a cadeia de conexão de um servidor que já roda (o
/// usuário precisa poder criar bancos e usuários), ou, sem ela, um contêiner do Testcontainers (precisa do Docker). O CI e a
/// máquina de quem tem Docker usam o contêiner, na versão do ambiente real.
/// </summary>
public static class PostgresServer
{
    public const string EnvironmentVariable = "ZELAFY_TEST_POSTGRES";

    // A mesma versão major do ambiente real. O PostGIS entra aqui (imagem postgis/postgis) com a busca por proximidade.
    public const string Image = "postgres:18";

    private static readonly Lazy<Task<string>> Administrator = new(Start);

    /// <summary>A cadeia de conexão de um usuário que cria e apaga bancos e usuários. Sobe o servidor na primeira chamada.</summary>
    public static Task<string> AdministratorConnectionString() => Administrator.Value;

    private static async Task<string> Start()
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        // O contêiner vive até o fim do processo de teste; o Ryuk, do Testcontainers, o remove depois.
        var container = new PostgreSqlBuilder(Image).Build();
        await container.StartAsync();
        return container.GetConnectionString();
    }
}
