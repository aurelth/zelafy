using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Data;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Identity;

public class IdentityMigrationTests
{
    // Quantas migrations o módulo tem: o histórico do banco precisa ter uma linha para cada, nem a mais nem a menos.
    private static int MigrationCount
    {
        get
        {
            using var db = new IdentityDbContext(IdentityDbOptions.ForDesignTime());
            return db.Database.GetMigrations().Count();
        }
    }

    private static async Task<long> Count(TestDatabase database, string sql, params NpgsqlParameter[] parameters)
        => await database.Scalar<long>(sql, parameters);

    [Fact]
    public async Task WithTheFlagOn_TheStartupCreatesTheSchemaTablesAndHistory()
    {
        await using var database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(database.ConnectionString);

        (await Count(database, "SELECT count(*) FROM information_schema.schemata WHERE schema_name = 'identity'")).Should().Be(1);
        (await Count(
            database,
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'identity' "
            + "AND table_name IN ('users', 'login_challenges', 'user_sessions', 'discarded_photos', 'migrations_history')"))
            .Should().Be(5);
        (await Count(database, "SELECT count(*) FROM identity.migrations_history")).Should().Be(MigrationCount);
    }

    [Fact]
    public async Task TheStartup_LogsTheStartAndTheEndOfTheModuleMigration()
    {
        await using var database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(database.ConnectionString);

        var records = host.Logs.Records.Where(record => record.EventId is 3004 or 3005).ToList();
        records.Select(record => record.EventId).Should().Equal(3004, 3005);
        records.Should().OnlyContain(record => record.Level == LogLevel.Information && record.Message.Contains("Identity"));
    }

    [Fact]
    public async Task WithTheFlagOff_NothingIsCreated()
    {
        await using var database = await TestDatabase.Create();
        await using var host = IdentityHost.For(database.ConnectionString, migrateOnStart: false);

        await host.RunHostedServices();

        (await Count(database, "SELECT count(*) FROM information_schema.schemata WHERE schema_name = 'identity'")).Should().Be(0);
        host.Logs.Records.Select(record => record.EventId).Should().NotContain([3004, 3005, 3006]);
    }

    [Fact]
    public async Task MigratingAgain_ChangesNothing()
    {
        await using var database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(database.ConnectionString);

        await host.RunHostedServices();

        (await Count(database, "SELECT count(*) FROM identity.migrations_history")).Should().Be(MigrationCount);
    }

    [Fact]
    public async Task TwoProcessesStartingTogether_BothEndUpWithTheSchema()
    {
        await using var database = await TestDatabase.Create();
        await using var first = IdentityHost.For(database.ConnectionString, migrateOnStart: true);
        await using var second = IdentityHost.For(database.ConnectionString, migrateOnStart: true);

        await Task.WhenAll(first.RunHostedServices(), second.RunHostedServices());

        (await Count(database, "SELECT count(*) FROM identity.migrations_history")).Should().Be(MigrationCount);
        (await Count(database, "SELECT count(*) FROM identity.users")).Should().Be(0);
    }

    [Fact]
    public async Task AFailedMigration_StopsTheStartupAndIsLoggedAsCritical()
    {
        // Um banco que já tem um schema "identity" com uma tabela "users" incompatível: a migration inicial não cabe.
        await using var database = await TestDatabase.Create();
        await database.Execute("CREATE SCHEMA identity; CREATE TABLE identity.users (id uuid PRIMARY KEY);");
        await using var host = IdentityHost.For(database.ConnectionString, migrateOnStart: true);

        var act = host.RunHostedServices;

        await act.Should().ThrowAsync<PostgresException>();
        host.Logs.Records.Should().Contain(record => record.EventId == 3006 && record.Level == LogLevel.Critical);
        host.Logs.Records.Should().NotContain(record => record.EventId == 3005);
    }

    [Fact]
    public void TheModelMatchesTheMigrations_SoNoMigrationIsMissing()
    {
        using var db = new IdentityDbContext(IdentityDbOptions.ForDesignTime());

        db.Database.HasPendingModelChanges().Should().BeFalse(
            "uma mudança no modelo sem a migration correspondente deixaria o código e o banco de acordo só no papel");
    }

    [Fact]
    public async Task TheSchemaFollowsTheConventions_Snake_Case_Uuid_And_Timestamptz()
    {
        await using var database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(database.ConnectionString);

        async Task<string?> TypeOf(string table, string column) => await database.Scalar<string>(
            "SELECT data_type FROM information_schema.columns WHERE table_schema = 'identity' AND table_name = @table AND column_name = @column",
            new NpgsqlParameter("table", table),
            new NpgsqlParameter("column", column));

        (await TypeOf("users", "id")).Should().Be("uuid");
        (await TypeOf("users", "phone")).Should().Be("character varying");
        (await TypeOf("users", "created_at")).Should().Be("timestamp with time zone");
        (await TypeOf("users", "last_login_at")).Should().Be("timestamp with time zone");
        (await TypeOf("users", "name")).Should().Be("character varying");
        (await TypeOf("users", "roles")).Should().Be("ARRAY");
        (await TypeOf("users", "terms_version")).Should().Be("character varying");
        (await TypeOf("users", "terms_accepted_at")).Should().Be("timestamp with time zone");
        (await TypeOf("users", "photo_id")).Should().Be("uuid");
        (await TypeOf("users", "photo_removed_by_team")).Should().Be("boolean");
        (await TypeOf("discarded_photos", "storage_key")).Should().Be("character varying");
        (await TypeOf("discarded_photos", "discarded_at")).Should().Be("timestamp with time zone");
        (await TypeOf("login_challenges", "code_hash")).Should().Be("character varying");
        (await TypeOf("login_challenges", "failed_attempts")).Should().Be("integer");
        (await TypeOf("login_challenges", "locked_until")).Should().Be("timestamp with time zone");
        (await TypeOf("user_sessions", "token_hash")).Should().Be("character varying");
        (await TypeOf("user_sessions", "family_id")).Should().Be("uuid");
        (await TypeOf("user_sessions", "revoked_at")).Should().Be("timestamp with time zone");
    }

    [Fact]
    public async Task AnOldDatabaseWithUsers_IsUpgraded_AndTheUsersStayWithoutAProfile()
    {
        await using var database = await TestDatabase.Create();
        await using (var dataSource = NpgsqlDataSource.Create(database.ConnectionString))
        await using (var db = new IdentityDbContext(IdentityDbOptions.For(dataSource)))
        {
            var first = db.Database.GetMigrations().First();
            await db.GetService<IMigrator>().MigrateAsync(first);
        }

        var (_, phone) = TestPhones.New();
        await database.Execute(
            $"INSERT INTO identity.users (id, phone, created_at, last_login_at) VALUES ('{Guid.NewGuid()}', '{phone}', now(), now())");
        (await Count(database, "SELECT count(*) FROM identity.migrations_history")).Should().Be(1, "o banco antigo só tem a primeira migration");

        await using var host = await IdentityHost.Migrated(database.ConnectionString);

        (await Count(database, "SELECT count(*) FROM identity.migrations_history")).Should().Be(MigrationCount);
        (await Count(
            database,
            "SELECT count(*) FROM identity.users WHERE name IS NULL AND terms_version IS NULL AND terms_accepted_at IS NULL AND cardinality(roles) = 0 "
            + "AND photo_id IS NULL AND NOT photo_removed_by_team"))
            .Should().Be(1);

        await using var scope = host.CreateScope();
        var found = await scope.ServiceProvider.GetRequiredService<IUserRepository>()
            .FindByPhone(PhoneNumber.Create(phone).Value, default);
        found.Should().NotBeNull();
        found!.IsProfileComplete.Should().BeFalse();
        found.Roles.Should().BeEmpty();
    }

    [Fact]
    public async Task ThePhoneAndTheTokenHash_AreUniqueInTheDatabase()
    {
        await using var database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(database.ConnectionString);
        var (_, phone) = TestPhones.New();
        var user = Guid.NewGuid();
        await database.Execute($"INSERT INTO identity.users (id, phone, created_at, last_login_at) VALUES ('{user}', '{phone}', now(), now())");

        var duplicatePhone = () => database.Execute(
            $"INSERT INTO identity.users (id, phone, created_at, last_login_at) VALUES ('{Guid.NewGuid()}', '{phone}', now(), now())");

        (await duplicatePhone.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);

        var hash = new string('a', 64);
        await database.Execute(
            "INSERT INTO identity.user_sessions (id, user_id, family_id, token_hash, created_at, expires_at) "
            + $"VALUES ('{Guid.NewGuid()}', '{user}', '{Guid.NewGuid()}', '{hash}', now(), now())");
        var duplicateHash = () => database.Execute(
            "INSERT INTO identity.user_sessions (id, user_id, family_id, token_hash, created_at, expires_at) "
            + $"VALUES ('{Guid.NewGuid()}', '{user}', '{Guid.NewGuid()}', '{hash}', now(), now())");

        (await duplicateHash.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task ASessionNeedsAnExistingUser()
    {
        await using var database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(database.ConnectionString);

        var orphan = () => database.Execute(
            "INSERT INTO identity.user_sessions (id, user_id, family_id, token_hash, created_at, expires_at) "
            + $"VALUES ('{Guid.NewGuid()}', '{Guid.NewGuid()}', '{Guid.NewGuid()}', '{new string('b', 64)}', now(), now())");

        (await orphan.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
    }
}
