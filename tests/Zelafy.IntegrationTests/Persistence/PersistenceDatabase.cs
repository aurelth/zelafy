using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>
/// Um banco só da classe de testes, com as tabelas que ela usa. Os testes se isolam pelos identificadores:
/// cada um usa um id novo e só olha para as próprias linhas.
/// </summary>
public sealed class PersistenceDatabase : IAsyncLifetime
{
    public TestDatabase Database { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.Create();
        await Database.Execute(
            """
            CREATE TABLE items (id uuid PRIMARY KEY, name text NOT NULL);
            CREATE TABLE tags (
                id uuid PRIMARY KEY,
                value text NOT NULL,
                CONSTRAINT tags_value_unique UNIQUE (value) DEFERRABLE INITIALLY DEFERRED);
            CREATE TABLE alpha_rows (id uuid PRIMARY KEY, name text NOT NULL);
            CREATE TABLE beta_rows (id uuid PRIMARY KEY, name text NOT NULL);
            """);
    }

    public async Task DisposeAsync() => await Database.DisposeAsync();
}
