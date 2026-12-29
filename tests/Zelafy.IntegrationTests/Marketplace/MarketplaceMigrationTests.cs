using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Infrastructure.Cities;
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
            + "AND table_name IN ('professional_profiles', 'verification_documents', 'discarded_documents', 'notices', 'service_categories', 'catalog_services', 'catalog_questions', 'served_cities', 'waiting_list', 'orders', 'order_photos', 'proposals', 'hires', 'migrations_history')")).Should().Be(14);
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
            + "AND constraint_type = 'FOREIGN KEY' AND table_name NOT LIKE 'catalog_%' AND table_name NOT IN ('order_photos', 'proposals', 'hires')")).Should().Be(0, "cada módulo é dono do seu schema: o vínculo é só o id");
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

    private const string InitialMigration = "20261215231203_Initial";

    [Fact]
    public async Task ProfilesThatExistedBeforeTheDocuments_StartWithTheVerificationOpen()
    {
        await using var database = await TestDatabase.Create();
        await using (var dataSource = NpgsqlDataSource.Create(database.ConnectionString))
        await using (var db = new MarketplaceDbContext(MarketplaceDbOptions.For(dataSource)))
        {
            await db.Database.GetService<IMigrator>().MigrateAsync(InitialMigration);
        }

        var id = Guid.NewGuid();
        await database.Execute(
            "INSERT INTO marketplace.professional_profiles (user_id, services, cities, about, created_at, updated_at) "
            + $"VALUES ('{id}', ARRAY['cleaning'], ARRAY['blumenau'], 'Já existia.', now(), now())");

        await Migrate(database);

        (await database.Scalar<string>("SELECT status FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id)))
            .Should().Be("Incomplete");
        (await database.Scalar<string>("SELECT review_note FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id)))
            .Should().BeEmpty();
        (await database.Scalar<DateTimeOffset?>("SELECT submitted_at FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id)))
            .Should().BeNull();
        (await database.Scalar<string>("SELECT about FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id)))
            .Should().Be("Já existia.", "o que a pessoa já tinha salvo continua igual");
    }

    [Fact]
    public async Task TheVerificationColumns_FollowTheConventions()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        async Task<(string Type, string Nullable, int? Length)> Column(string table, string column)
        {
            await using var connection = await database.Open();
            await using var command = new NpgsqlCommand(
                "SELECT data_type, is_nullable, character_maximum_length FROM information_schema.columns "
                + "WHERE table_schema = 'marketplace' AND table_name = @table AND column_name = @column",
                connection);
            command.Parameters.AddWithValue("table", table);
            command.Parameters.AddWithValue("column", column);
            await using var reader = await command.ExecuteReaderAsync();
            (await reader.ReadAsync()).Should().BeTrue($"{table}.{column} precisa existir");
            return (reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetInt32(2));
        }

        (await Column("professional_profiles", "status")).Should().Be(("character varying", "NO", 20));
        (await Column("professional_profiles", "review_note")).Should().Be(("character varying", "NO", 300));
        (await Column("professional_profiles", "submitted_at")).Should().Be(("timestamp with time zone", "YES", null));
        (await Column("professional_profiles", "reviewed_at")).Should().Be(("timestamp with time zone", "YES", null));
        (await Column("verification_documents", "user_id")).Should().Be(("uuid", "NO", null));
        (await Column("verification_documents", "type")).Should().Be(("character varying", "NO", 20));
        (await Column("verification_documents", "storage_key")).Should().Be(("character varying", "NO", 200));
        (await Column("verification_documents", "content_type")).Should().Be(("character varying", "NO", 20));
        (await Column("verification_documents", "size_bytes")).Should().Be(("bigint", "NO", null));
        (await Column("verification_documents", "file_name")).Should().Be(("character varying", "NO", 100));
        (await Column("verification_documents", "uploaded_at")).Should().Be(("timestamp with time zone", "NO", null));
        (await Column("discarded_documents", "storage_key")).Should().Be(("character varying", "NO", 200));
        (await Column("discarded_documents", "discarded_at")).Should().Be(("timestamp with time zone", "NO", null));
    }

    [Fact]
    public async Task ThereIsOneDocumentOfEachTypePerPerson_EnforcedByTheDatabase()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);
        var id = Guid.NewGuid();
        string Insert(string type, string key) =>
            "INSERT INTO marketplace.verification_documents (user_id, type, storage_key, content_type, size_bytes, file_name, uploaded_at) "
            + $"VALUES ('{id}', '{type}', '{key}', 'image/jpeg', 10, 'foto.jpg', now())";
        await database.Execute(Insert("id-front", "k1"));
        await database.Execute(Insert("id-back", "k2"));

        var again = () => database.Execute(Insert("id-front", "k3"));

        await again.Should().ThrowAsync<PostgresException>().Where(error => error.SqlState == PostgresErrorCodes.UniqueViolation);
        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.key_column_usage WHERE table_schema = 'marketplace' "
            + "AND constraint_name = 'pk_verification_documents'")).Should().Be(2);
    }

    [Fact]
    public async Task TheListOfFilesToErase_RefusesTheSameKeyTwice()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);
        var insert = "INSERT INTO marketplace.discarded_documents (storage_key, discarded_at) VALUES ('verification/x/id-front/1', now())";
        await database.Execute(insert);

        var again = () => database.Execute(insert);

        await again.Should().ThrowAsync<PostgresException>().Where(error => error.SqlState == PostgresErrorCodes.UniqueViolation);
    }

    private const string BeforeTheReviewers = "20261216174438_AddVerification";

    [Fact]
    public async Task DecisionsThatExistedBeforeTheReviewerWasRecorded_KeepTheirStatus_AndHaveNoReviewer()
    {
        await using var database = await TestDatabase.Create();
        await using (var dataSource = NpgsqlDataSource.Create(database.ConnectionString))
        await using (var db = new MarketplaceDbContext(MarketplaceDbOptions.For(dataSource)))
        {
            await db.Database.GetService<IMigrator>().MigrateAsync(BeforeTheReviewers);
        }

        var id = Guid.NewGuid();
        await database.Execute(
            "INSERT INTO marketplace.professional_profiles (user_id, services, cities, about, status, review_note, submitted_at, reviewed_at, created_at, updated_at) "
            + $"VALUES ('{id}', ARRAY['cleaning'], ARRAY['blumenau'], '', 'Approved', '', now(), now(), now(), now())");

        await Migrate(database);

        (await database.Scalar<string>("SELECT status FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id))).Should().Be("Approved");
        (await database.Scalar<Guid?>("SELECT reviewed_by FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id))).Should().BeNull();
    }

    [Fact]
    public async Task TheNoticeColumns_FollowTheConventions_AndOnlyThePendingOnesAreIndexed()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        async Task<(string Type, string Nullable, int? Length)> Column(string table, string column)
        {
            await using var connection = await database.Open();
            await using var command = new NpgsqlCommand(
                "SELECT data_type, is_nullable, character_maximum_length FROM information_schema.columns "
                + "WHERE table_schema = 'marketplace' AND table_name = @table AND column_name = @column",
                connection);
            command.Parameters.AddWithValue("table", table);
            command.Parameters.AddWithValue("column", column);
            await using var reader = await command.ExecuteReaderAsync();
            (await reader.ReadAsync()).Should().BeTrue($"{table}.{column} precisa existir");
            return (reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetInt32(2));
        }

        (await Column("professional_profiles", "reviewed_by")).Should().Be(("uuid", "YES", null));
        (await Column("notices", "id")).Should().Be(("uuid", "NO", null));
        (await Column("notices", "user_id")).Should().Be(("uuid", "NO", null));
        (await Column("notices", "kind")).Should().Be(("character varying", "NO", 20));
        (await Column("notices", "created_at")).Should().Be(("timestamp with time zone", "NO", null));
        (await Column("notices", "attempts")).Should().Be(("integer", "NO", null));
        (await Column("notices", "last_attempt_at")).Should().Be(("timestamp with time zone", "YES", null));
        (await Column("notices", "sent_at")).Should().Be(("timestamp with time zone", "YES", null));
        (await Column("notices", "gave_up_at")).Should().Be(("timestamp with time zone", "YES", null));
        (await database.Scalar<long>(
            "SELECT count(*) FROM pg_indexes WHERE schemaname = 'marketplace' AND tablename = 'notices' "
            + "AND indexdef LIKE '%WHERE%sent_at IS NULL%gave_up_at IS NULL%'")).Should().Be(1);
        (await database.Scalar<long>(
            "SELECT count(*) FROM information_schema.table_constraints WHERE table_schema = 'marketplace' "
            + "AND constraint_type = 'FOREIGN KEY' AND table_name = 'notices'")).Should().Be(0, "o aviso aponta para a pessoa só pelo id");
    }

    private const string BeforeTheCatalog = "20261217132136_AddReviewerAndNotices";

    private static async Task MigrateTo(TestDatabase database, string migration)
    {
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        await using var db = new MarketplaceDbContext(MarketplaceDbOptions.For(dataSource));
        await db.Database.GetService<IMigrator>().MigrateAsync(migration);
    }

    [Fact]
    public async Task TheCatalogMigration_KeepsTheCodesThatWereAlreadyInUse_AndBringsTheApprovedList()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        (await database.Scalar<string[]>("SELECT array_agg(code::text ORDER BY position) FROM marketplace.service_categories WHERE is_active"))
            .Should().Equal("air-conditioning", "general-repairs", "cleaning", "electrical", "plumbing", "painting");
        (await database.Scalar<string[]>("SELECT array_agg(code::text ORDER BY position) FROM marketplace.served_cities WHERE is_active"))
            .Should().Equal("blumenau", "florianopolis", "balneario-camboriu", "itapema", "joinville", "itajai");
        (await database.Scalar<long>("SELECT count(*) FROM marketplace.catalog_services WHERE is_active")).Should().Be(18);
        (await database.Scalar<long>("SELECT count(*) FROM marketplace.catalog_questions WHERE service_code IS NOT NULL")).Should().Be(36);
        (await database.Scalar<string>("SELECT text FROM marketplace.catalog_questions WHERE service_code IS NULL")).Should().Be("Como é o imóvel?");
        (await database.Scalar<long>(
            "SELECT count(*) FROM marketplace.catalog_questions WHERE (kind IN ('One', 'Many')) <> (cardinality(options) >= 2)"))
            .Should().Be(0, "pergunta de escolha tem opções, e as outras não");
        (await database.Scalar<long>("SELECT count(*) FROM marketplace.catalog_services s WHERE NOT EXISTS (SELECT 1 FROM marketplace.catalog_questions q WHERE q.service_code = s.code)"))
            .Should().Be(0, "todo serviço do lançamento tem ao menos uma pergunta própria");
    }

    [Fact]
    public async Task TheCitiesOfTheLaunch_HaveTheIbgeCodeOfTheOfficialList()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);
        await using var connection = await database.Open();
        await using var command = new NpgsqlCommand("SELECT ibge_code, name, state FROM marketplace.served_cities", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var directory = new IbgeMunicipalityDirectory();

        var checkedCities = 0;
        while (await reader.ReadAsync())
        {
            directory.Find(reader.GetInt32(0)).Should().Be(new Municipality(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
            checkedCities++;
        }

        checkedCities.Should().Be(6);
    }

    [Fact]
    public async Task ProfilesThatChoseACategory_GetAllItsServices_AndGoBackToTheCategoryIfTheMigrationIsUndone()
    {
        await using var database = await TestDatabase.Create();
        await MigrateTo(database, BeforeTheCatalog);
        var id = Guid.NewGuid();
        await database.Execute(
            "INSERT INTO marketplace.professional_profiles (user_id, services, cities, about, status, review_note, created_at, updated_at) "
            + $"VALUES ('{id}', ARRAY['cleaning', 'painting'], ARRAY['blumenau'], '', 'Approved', '', now(), '2026-12-20T10:00:00Z')");

        async Task<string[]?> Services() => await database.Scalar<string[]>(
            "SELECT services FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id));

        await Migrate(database);
        (await Services()).Should().Equal(
            "cleaning-home", "cleaning-post-construction", "cleaning-upholstery", "painting-walls-and-ceilings", "painting-doors-and-windows");
        (await database.Scalar<DateTime>("SELECT updated_at FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", id)))
            .Should().Be(new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc), "não foi a pessoa que mexeu");

        await MigrateTo(database, BeforeTheCatalog);
        (await Services()).Should().Equal("cleaning", "painting");
    }

    private const string BeforeTheOrders = "20261227004512_AddWaitingList";

    [Fact]
    public async Task TheNoticesThatExisted_SurviveTheNewName_AndTheWayBack()
    {
        await using var database = await TestDatabase.Create();
        await MigrateTo(database, BeforeTheOrders);
        var id = Guid.NewGuid();
        await database.Execute(
            "INSERT INTO marketplace.verification_notices (id, user_id, kind, created_at, attempts) "
            + $"VALUES ('{id}', gen_random_uuid(), 'Approved', now(), 2)");

        await Migrate(database);
        (await database.Scalar<int>($"SELECT attempts FROM marketplace.notices WHERE id = '{id}' AND ibge_code IS NULL")).Should().Be(2);
        (await database.Scalar<string[]>("SELECT array_agg(indexname::text ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'marketplace' AND tablename = 'notices'"))
            .Should().Equal("ix_notices_created_at", "ix_notices_user_id_created_at", "pk_notices");
        await database.Execute(
            "INSERT INTO marketplace.notices (id, user_id, kind, ibge_code, created_at, attempts) "
            + "VALUES (gen_random_uuid(), gen_random_uuid(), 'CityOpened', 4204202, now(), 0)");

        await MigrateTo(database, BeforeTheOrders);
        (await database.Scalar<string[]>("SELECT array_agg(kind::text) FROM marketplace.verification_notices")).Should().Equal("Approved");
    }

    [Fact]
    public async Task AnOrder_HasOneCurrentHireAtATime_AndNothingAboutWhoPays()
    {
        await using var database = await TestDatabase.Create();
        await Migrate(database);

        (await database.Scalar<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_hires_current_order'"))
            .Should().Contain("UNIQUE").And.Contain("order_id").And.Contain("AwaitingPayment").And.Contain("Paid");
        (await database.Scalar<string[]>("SELECT array_agg(column_name::text ORDER BY column_name) FROM information_schema.columns WHERE table_schema = 'marketplace' AND table_name = 'hires'"))
            .Should().Equal(
                "amount_cents", "cancelled_at", "cancelled_by", "created_at", "fee_cents", "id", "method", "order_id", "paid_at", "pix_code",
                "professional_id", "proposal_id", "refunded_at", "service_date", "service_period", "status");
    }
}
