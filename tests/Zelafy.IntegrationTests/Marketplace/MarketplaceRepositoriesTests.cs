using System.Data.Common;
using Npgsql;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Infrastructure.Data;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>Uma "sessão" de um processo só: uma conexão própria, sem transação. Dois destes são dois processos de verdade.</summary>
internal sealed class OwnConnectionSession(NpgsqlDataSource dataSource) : IDbSession, IAsyncDisposable
{
    private NpgsqlConnection? _connection;

    public DbTransaction? Transaction => null;

    public async ValueTask<DbConnection> GetOpenConnection(CancellationToken cancellationToken)
    {
        if (_connection is null)
        {
            _connection = dataSource.CreateConnection();
            await _connection.OpenAsync(cancellationToken);
        }

        return _connection;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}

/// <summary>Os repositórios da fila do Admin e dos avisos, direto sobre um PostgreSQL de verdade (a regra de cada consulta está no SQL).</summary>
public sealed class MarketplaceRepositoriesTests : IAsyncLifetime
{
    private static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    // Em milissegundos inteiros: o banco guarda microssegundos, e o teste não deve depender de arredondamento.
    private static readonly DateTimeOffset T0 = new(2026, 12, 17, 12, 0, 0, 123, TimeSpan.Zero);

    private static readonly Guid Reviewer = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private readonly List<OwnConnectionSession> _sessions = [];

    private TestDatabase _database = null!;

    private NpgsqlDataSource _dataSource = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.Create();
        _dataSource = NpgsqlDataSource.Create(_database.ConnectionString);
        await new MarketplaceMigrator(_dataSource).Migrate(default);
    }

    public async Task DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            await session.DisposeAsync();
        }

        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
    }

    private static readonly ProfileOptions Options = new([new CatalogOption("cleaning", true)], [new CatalogOption("blumenau", true)]);

    private MarketplaceDb NewProcess()
    {
        var session = new OwnConnectionSession(_dataSource);
        _sessions.Add(session);
        return new MarketplaceDb(session);
    }

    private async Task<ProfessionalProfile> InReview(ProfessionalProfileRepository profiles, DateTimeOffset submittedAt)
    {
        var profile = ProfessionalProfile.Create(Guid.NewGuid(), ["cleaning"], ["blumenau"], null, Options, T0).Value;
        await profiles.Add(profile, default);
        profile.Submit(AllFour, submittedAt).IsSuccess.Should().BeTrue();
        await profiles.UpdateVerification(profile, default);
        return profile;
    }

    // --- A fila ---

    [Fact]
    public async Task TheQueue_ListsTheOldestWaitingFirst_AndTheDecidedOnesMostRecentFirst()
    {
        var profiles = new ProfessionalProfileRepository(NewProcess());
        var newest = await InReview(profiles, T0.AddHours(30));
        var oldest = await InReview(profiles, T0.AddHours(1));
        var middle = await InReview(profiles, T0.AddHours(10));
        var firstApproved = await InReview(profiles, T0.AddHours(2));
        var secondApproved = await InReview(profiles, T0.AddHours(3));
        firstApproved.Approve(Reviewer, T0.AddDays(2)).IsSuccess.Should().BeTrue();
        secondApproved.Approve(Reviewer, T0.AddDays(3)).IsSuccess.Should().BeTrue();
        await profiles.UpdateVerification(firstApproved, default);
        await profiles.UpdateVerification(secondApproved, default);

        var waiting = await profiles.ListByStatus(VerificationStatus.InReview, 10, default);
        var approved = await profiles.ListByStatus(VerificationStatus.Approved, 10, default);

        waiting.Select(profile => profile.UserId).Should().Equal(oldest.UserId, middle.UserId, newest.UserId);
        approved.Select(profile => profile.UserId).Should().Equal(secondApproved.UserId, firstApproved.UserId);
    }

    [Fact]
    public async Task TheQueue_RespectsTheLimit_AndKeepsTheOldestOnes()
    {
        var profiles = new ProfessionalProfileRepository(NewProcess());
        var ids = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            ids.Add((await InReview(profiles, T0.AddMinutes(index))).UserId);
        }

        var listed = await profiles.ListByStatus(VerificationStatus.InReview, 3, default);

        listed.Select(profile => profile.UserId).Should().Equal(ids.Take(3));
    }

    [Fact]
    public async Task TheQueue_NeverListsWhoDidNotSendTheDocuments_AndTheCountsSeeEveryState()
    {
        var profiles = new ProfessionalProfileRepository(NewProcess());
        await profiles.Add(ProfessionalProfile.Create(Guid.NewGuid(), ["cleaning"], ["blumenau"], null, Options, T0).Value, default);
        await InReview(profiles, T0.AddHours(1));
        await InReview(profiles, T0.AddHours(2));
        var adjusting = await InReview(profiles, T0.AddHours(3));
        adjusting.RequestAdjustment(Reviewer, "Motivo.", T0.AddDays(1));
        await profiles.UpdateVerification(adjusting, default);

        var counts = await profiles.CountByStatus(default);
        var adjustmentList = await profiles.ListByStatus(VerificationStatus.NeedsAdjustment, 10, default);

        counts.Should().BeEquivalentTo(new Dictionary<VerificationStatus, int>
        {
            [VerificationStatus.Incomplete] = 1,
            [VerificationStatus.InReview] = 2,
            [VerificationStatus.NeedsAdjustment] = 1,
        });
        counts.Should().NotContainKey(VerificationStatus.Approved, "um estado sem ninguém não aparece: quem lê usa zero");
        adjustmentList.Should().ContainSingle().Which.UserId.Should().Be(adjusting.UserId);
    }

    [Fact]
    public async Task WhoDecided_IsSavedWithTheDecision_AndClearedWhenThePersonSendsAgain()
    {
        var profiles = new ProfessionalProfileRepository(NewProcess());
        var profile = await InReview(profiles, T0.AddHours(1));
        profile.RequestAdjustment(Reviewer, "Motivo.", T0.AddDays(1));
        await profiles.UpdateVerification(profile, default);

        var decided = await profiles.Find(profile.UserId, default);
        decided!.ReviewedBy.Should().Be(Reviewer);
        decided.ReviewedAt.Should().Be(T0.AddDays(1));

        decided.Submit(AllFour, T0.AddDays(2)).IsSuccess.Should().BeTrue();
        await profiles.UpdateVerification(decided, default);

        var again = await profiles.Find(profile.UserId, default);
        again!.ReviewedBy.Should().BeNull();
        again.ReviewedAt.Should().BeNull();
    }

    [Fact]
    public async Task AskingForAnEmptyOrNegativeLimit_IsACallerError()
    {
        var profiles = new ProfessionalProfileRepository(NewProcess());
        var notices = new VerificationNoticeRepository(NewProcess());

        var emptyQueue = () => profiles.ListByStatus(VerificationStatus.InReview, 0, default);
        var emptyNotices = () => notices.ListDue(T0, 0, default);

        await emptyQueue.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await emptyNotices.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // --- Os avisos ---

    private static VerificationNotice WithAttempts(Guid userId, DateTimeOffset createdAt, params DateTimeOffset[] attempts)
    {
        var notice = VerificationNotice.Create(userId, VerificationNoticeKind.Approved, createdAt);
        foreach (var at in attempts)
        {
            notice.StartAttempt(at);
        }

        return notice;
    }

    [Fact]
    public async Task TheDueNotices_ComeFromTheSameRuleAsTheDomain_OnEveryEdgeOfTheWaits()
    {
        var notices = new VerificationNoticeRepository(NewProcess());
        var now = T0.AddHours(1);
        var all = new List<VerificationNotice>
        {
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddSeconds(-30)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddSeconds(-59)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddSeconds(-60)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddSeconds(-61)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddMinutes(-9), now.AddMinutes(-4).AddSeconds(-59)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddMinutes(-9), now.AddMinutes(-5)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddMinutes(-9), now.AddMinutes(-6)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddMinutes(-12), now.AddMinutes(-8), now.AddMinutes(-6)),
            WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddMinutes(-12), now.AddMinutes(-8), now.AddMinutes(-1)),
        };
        var sent = WithAttempts(Guid.NewGuid(), now.AddMinutes(-20), now.AddMinutes(-10));
        sent.MarkSent(now.AddMinutes(-10));
        var gaveUp = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.NeedsAdjustment, now.AddMinutes(-20));
        gaveUp.GiveUp(now.AddMinutes(-5));
        all.AddRange([sent, gaveUp]);
        foreach (var notice in all)
        {
            await notices.Add(notice, default);
        }

        var fromTheDatabase = await notices.ListDue(now, 100, default);

        var expected = all.Where(notice => notice.IsDue(now)).Select(notice => notice.Id).ToList();
        expected.Should().HaveCountGreaterThan(3, "a comparação não pode passar no vazio");
        fromTheDatabase.Select(notice => notice.Id).Should().BeEquivalentTo(expected);
        fromTheDatabase.Should().NotContain(notice => notice.Id == sent.Id || notice.Id == gaveUp.Id);
    }

    [Fact]
    public async Task TheDueNotices_AreOldestFirst_LimitedAndRoundTripEveryField()
    {
        var notices = new VerificationNoticeRepository(NewProcess());
        var older = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.NeedsAdjustment, T0);
        var newer = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0.AddMinutes(1));
        var newest = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0.AddMinutes(2));
        await notices.Add(newest, default);
        await notices.Add(older, default);
        await notices.Add(newer, default);

        var listed = await notices.ListDue(T0.AddMinutes(5), 2, default);

        listed.Select(notice => notice.Id).Should().Equal(older.Id, newer.Id);
        var first = listed[0];
        first.UserId.Should().Be(older.UserId);
        first.Kind.Should().Be(VerificationNoticeKind.NeedsAdjustment);
        first.CreatedAt.Should().Be(T0);
        first.Attempts.Should().Be(0);
        first.LastAttemptAt.Should().BeNull();
        first.SentAt.Should().BeNull();
        first.GaveUpAt.Should().BeNull();
    }

    [Fact]
    public async Task OfTwoProcessesReservingTheSameAttempt_OnlyOneWins()
    {
        var first = new VerificationNoticeRepository(NewProcess());
        var second = new VerificationNoticeRepository(NewProcess());
        var notice = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0);
        await first.Add(notice, default);
        var seenByFirst = (await first.ListDue(T0, 10, default)).Single(candidate => candidate.Id == notice.Id);
        var seenBySecond = (await second.ListDue(T0, 10, default)).Single(candidate => candidate.Id == notice.Id);

        var results = await Task.WhenAll(first.TryStartAttempt(seenByFirst, T0, default), second.TryStartAttempt(seenBySecond, T0, default));

        results.Count(won => won).Should().Be(1);
        seenByFirst.Attempts.Should().Be(results[0] ? 1 : 0);
        seenBySecond.Attempts.Should().Be(results[1] ? 1 : 0);
        (await first.ListDue(T0.AddMinutes(30), 10, default)).Single(candidate => candidate.Id == notice.Id).Attempts.Should().Be(1);
    }

    [Fact]
    public async Task AReservationOverAStaleCopy_Loses_EvenWhenNobodyIsRacing()
    {
        var notices = new VerificationNoticeRepository(NewProcess());
        var notice = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0);
        await notices.Add(notice, default);
        var stale = (await notices.ListDue(T0, 10, default)).Single(candidate => candidate.Id == notice.Id);
        var fresh = (await notices.ListDue(T0, 10, default)).Single(candidate => candidate.Id == notice.Id);
        (await notices.TryStartAttempt(fresh, T0, default)).Should().BeTrue();

        var again = await notices.TryStartAttempt(stale, T0.AddSeconds(5), default);

        again.Should().BeFalse("a cópia velha achava que ainda não havia tentativa");
        stale.Attempts.Should().Be(0, "quem perde não muda o próprio objeto");
        (await _database.Scalar<int>("SELECT attempts FROM marketplace.verification_notices WHERE id = @id", new NpgsqlParameter("id", notice.Id))).Should().Be(1);
    }

    [Fact]
    public async Task ANoticeThatWasSentOrGivenUp_CannotBeReservedSentOrClosedAgain()
    {
        var notices = new VerificationNoticeRepository(NewProcess());
        var sent = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0);
        var closed = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0);
        await notices.Add(sent, default);
        await notices.Add(closed, default);
        await notices.MarkSent(sent.Id, T0.AddSeconds(1), default);
        await notices.GiveUp(closed.Id, T0.AddSeconds(1), default);

        // Nada mais pode mudar: nem o envio depois da desistência, nem a desistência depois do envio, nem uma nova reserva.
        await notices.GiveUp(sent.Id, T0.AddSeconds(2), default);
        await notices.MarkSent(closed.Id, T0.AddSeconds(2), default);
        var reservedSent = await notices.TryStartAttempt(sent, T0.AddSeconds(2), default);
        var reservedClosed = await notices.TryStartAttempt(closed, T0.AddSeconds(2), default);

        reservedSent.Should().BeFalse();
        reservedClosed.Should().BeFalse();
        async Task<bool> Has(string column, Guid id) => await _database.Scalar<bool>(
            $"SELECT {column} IS NOT NULL FROM marketplace.verification_notices WHERE id = @id", new NpgsqlParameter("id", id));

        (await Has("gave_up_at", sent.Id)).Should().BeFalse("o aviso enviado não vira desistido");
        (await Has("sent_at", closed.Id)).Should().BeFalse("o aviso desistido não vira enviado");
        (await _database.Scalar<bool>(
            "SELECT sent_at = @at FROM marketplace.verification_notices WHERE id = @id",
            new NpgsqlParameter("at", T0.AddSeconds(1)),
            new NpgsqlParameter("id", sent.Id))).Should().BeTrue("o instante do envio é o primeiro, não o da segunda tentativa");
    }

    [Fact]
    public async Task TheStoredKind_IsTheNameOfTheKind_NotAnOrdinal()
    {
        var notices = new VerificationNoticeRepository(NewProcess());
        var approved = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.Approved, T0);
        var adjusting = VerificationNotice.Create(Guid.NewGuid(), VerificationNoticeKind.NeedsAdjustment, T0);
        await notices.Add(approved, default);
        await notices.Add(adjusting, default);

        (await _database.Scalar<string>("SELECT kind FROM marketplace.verification_notices WHERE id = @id", new NpgsqlParameter("id", approved.Id))).Should().Be("Approved");
        (await _database.Scalar<string>("SELECT kind FROM marketplace.verification_notices WHERE id = @id", new NpgsqlParameter("id", adjusting.Id))).Should().Be("NeedsAdjustment");
    }
}
