using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;
using Zelafy.Marketplace.Infrastructure.Data;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Marketplace;

public class MarketplaceMigrationTests
{
    // Quantas migrations o módulo tem: o histórico do banco precisa ter uma linha para cada, nem a mais nem a menos.
    private static int MigrationCount
    {
        get
        {
            using var db = new MarketplaceDbContext(MarketplaceDbOptions.ForDesignTime());
            return db.Database.GetMigrations().Count();
        }
    }

    private static async Task Migrate(TestDatabase database)
    {
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        IModuleMigrator migrator = new MarketplaceMigrator(dataSource);
        await migrator.Migrate(default);
    }

    [Fact]
    public async Task TheMigrator_CreatesTheSchemaTheTableAndTheHistoryOfTheModule()
    {
        await using var database = await TestDatabase.Create();

        await Migrate(database);

        (await database.Scalar<long>("SELECT count(*) FROM information_schema.schemata WHERE schema_name = 'marketplace'")).Should().Be(1);
        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'marketplace' "
            + "AND table_name IN ('professional_profiles', 'migrations_history')")).Should().Be(2);
        (await database.Scalar<long>("SELECT count(*) FROM marketplace.migrations_history")).Should().Be(MigrationCount);
    }

    [Fact]
    public async Task TheModule_KeepsToItsOwnSchema_NothingIsCreatedInIdentityOrPublic()
    {
        await using var database = await TestDatabase.Create();

        await Migrate(database);

        (await database.Scalar<long>("SELECT count(*) FROM information_schema.schemata WHERE schema_name = 'identity'")).Should().Be(0);
        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'")).Should().Be(0);
    }

    [Fact]
    public async Task MigratingAgain_ChangesNothing()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        await Migrate(database);

        (await database.Scalar<long>("SELECT count(*) FROM marketplace.migrations_history")).Should().Be(MigrationCount);
    }

    [Fact]
    public void TheModelMatchesTheMigrations_SoNoMigrationIsMissing()
    {
        using var db = new MarketplaceDbContext(MarketplaceDbOptions.ForDesignTime());

        db.Database.HasPendingModelChanges().Should().BeFalse(
            "uma mudança no modelo sem a migration correspondente deixaria o código e o banco de acordo só no papel");
    }

    [Fact]
    public async Task TheSchemaFollowsTheConventions_Snake_Case_Uuid_Arrays_And_Timestamptz()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        async Task<string?> TypeOf(string column) => await database.Scalar<string>(
            "SELECT data_type FROM information_schema.columns WHERE table_schema = 'marketplace' "
            + "AND table_name = 'professional_profiles' AND column_name = @column",
            new NpgsqlParameter("column", column));

        (await TypeOf("user_id")).Should().Be("uuid");
        (await TypeOf("services")).Should().Be("ARRAY");
        (await TypeOf("cities")).Should().Be("ARRAY");
        (await TypeOf("about")).Should().Be("character varying");
        (await TypeOf("created_at")).Should().Be("timestamp with time zone");
        (await TypeOf("updated_at")).Should().Be("timestamp with time zone");
        (await database.Scalar<int>(
            "SELECT character_maximum_length FROM information_schema.columns WHERE table_schema = 'marketplace' "
            + "AND table_name = 'professional_profiles' AND column_name = 'about'")).Should().Be(300);
    }

    [Fact]
    public async Task ThereIsOneProfilePerPerson_AndNoLinkToAnotherModulesTables()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.table_constraints WHERE table_schema = 'marketplace' "
            + "AND table_name = 'professional_profiles' AND constraint_type = 'PRIMARY KEY'")).Should().Be(1);
        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.key_column_usage WHERE table_schema = 'marketplace' "
            + "AND table_name = 'professional_profiles' AND column_name = 'user_id' "
            + "AND constraint_name = 'pk_professional_profiles'")).Should().Be(1);
        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.table_constraints WHERE table_schema = 'marketplace' "
            + "AND constraint_type = 'FOREIGN KEY'")).Should().Be(0, "cada módulo é dono do seu schema: o vínculo é só o id");
    }

    [Fact]
    public async Task TheDatabase_RefusesTheSameProfileTwice()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);
        var id = Guid.NewGuid();
        var insert = "INSERT INTO marketplace.professional_profiles (user_id, services, cities, about, created_at, updated_at) "
            + $"VALUES ('{id}', ARRAY['cleaning'], ARRAY['blumenau'], '', now(), now())";
        await database.Execute(insert);

        var again = () => database.Execute(insert);

        await again.Should().ThrowAsync<PostgresException>().Where(error => error.SqlState == PostgresErrorCodes.UniqueViolation);
    }
}
