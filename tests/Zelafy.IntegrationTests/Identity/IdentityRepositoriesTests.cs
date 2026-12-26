using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.IntegrationTests.Identity;

public class IdentityRepositoriesTests(IdentityDatabase fixture) : IClassFixture<IdentityDatabase>
{
    // Instantes em milissegundos inteiros: o banco guarda microssegundos, e o teste não deve depender de arredondamento.
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 12, 0, 0, 123, TimeSpan.Zero);

    private static PhoneNumber NewPhone() => PhoneNumber.Create(TestPhones.New().Formatted).Value;

    private static async Task<T> Using<T>(IdentityHost host, Func<IServiceProvider, Task<T>> body)
    {
        await using var scope = host.CreateScope();
        return await body(scope.ServiceProvider);
    }

    private IdentityHost Host => fixture.Host;

    [Fact]
    public async Task AUser_RoundTripsThroughTheDatabase()
    {
        var phone = NewPhone();
        var user = User.Register(Guid.NewGuid(), phone, T0);

        await Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Add(user, default);
            return 0;
        });

        var byId = await Using(Host, services => services.GetRequiredService<IUserRepository>().Find(user.Id, default));
        var byPhone = await Using(Host, services => services.GetRequiredService<IUserRepository>().FindByPhone(phone, default));

        byId.Should().NotBeNull();
        byId!.Id.Should().Be(user.Id);
        byId.Phone.Should().Be(phone);
        byId.CreatedAt.Should().Be(T0);
        byId.LastLoginAt.Should().Be(T0);
        byPhone!.Id.Should().Be(user.Id);
    }

    [Fact]
    public async Task TheDiscardedPhotos_ComeOldestFirst_UpToTheLimit_AndAFinishedOneLeavesTheList()
    {
        var prefix = $"profile-photos/{Guid.NewGuid():N}/";
        var inThePast = T0.AddYears(-20);
        await Using(Host, async services =>
        {
            var discards = services.GetRequiredService<IDiscardedPhotoRepository>();
            await discards.Add(prefix + "3", inThePast.AddMinutes(2), default);
            await discards.Add(prefix + "1", inThePast, default);
            await discards.Add(prefix + "2", inThePast.AddMinutes(1), default);
            return 0;
        });

        var firstTwo = await Using(Host, services => services.GetRequiredService<IDiscardedPhotoRepository>().ListPending(2, default));
        await Using(Host, async services =>
        {
            await services.GetRequiredService<IDiscardedPhotoRepository>().Complete(prefix + "1", default);
            await services.GetRequiredService<IDiscardedPhotoRepository>().Complete(prefix + "nao-existe", default);
            return 0;
        });
        var rest = await Using(Host, services => services.GetRequiredService<IDiscardedPhotoRepository>().ListPending(2, default));

        firstTwo.Should().Equal(prefix + "1", prefix + "2");
        rest.Should().Equal(prefix + "2", prefix + "3");
    }

    [Fact]
    public async Task AnUnknownUser_IsNull()
    {
        var repository = await Using(Host, services => services.GetRequiredService<IUserRepository>().Find(Guid.NewGuid(), default));
        var byPhone = await Using(Host, services => services.GetRequiredService<IUserRepository>().FindByPhone(NewPhone(), default));

        repository.Should().BeNull();
        byPhone.Should().BeNull();
    }

    [Fact]
    public async Task ManyUsers_AreReadInOneGo_AndTheOnesThatDoNotExistAreLeftOut()
    {
        var first = User.Register(Guid.NewGuid(), NewPhone(), T0);
        var second = User.Register(Guid.NewGuid(), NewPhone(), T0);
        var stranger = User.Register(Guid.NewGuid(), NewPhone(), T0);
        await Using(Host, async services =>
        {
            var users = services.GetRequiredService<IUserRepository>();
            await users.Add(first, default);
            await users.Add(second, default);
            await users.Add(stranger, default);
            return 0;
        });

        var found = await Using(Host, services => services.GetRequiredService<IUserRepository>()
            .FindMany([first.Id, second.Id, Guid.NewGuid()], default));

        found.Select(user => user.Id).Should().BeEquivalentTo([first.Id, second.Id]);
        found.Single(user => user.Id == first.Id).Phone.Should().Be(first.Phone);
    }

    [Fact]
    public async Task AskingForNoUsers_ReturnsNothing()
    {
        var found = await Using(Host, services => services.GetRequiredService<IUserRepository>().FindMany([], default));

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task ThePhoneIsStoredAsE164Text()
    {
        var phone = NewPhone();
        await Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Add(User.Register(Guid.NewGuid(), phone, T0), default);
            return 0;
        });

        var stored = await fixture.Database.Scalar<string>(
            "SELECT phone FROM identity.users WHERE phone = @phone", new NpgsqlParameter("phone", phone.E164));

        stored.Should().Be(phone.E164);
    }

    [Fact]
    public async Task TwoUsersWithTheSamePhone_CannotBeStored()
    {
        var phone = NewPhone();
        await Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Add(User.Register(Guid.NewGuid(), phone, T0), default);
            return 0;
        });

        var duplicate = () => Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Add(User.Register(Guid.NewGuid(), phone, T0), default);
            return 0;
        });

        var failure = (await duplicate.Should().ThrowAsync<DbUpdateException>()).Which;
        failure.InnerException.Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task UpdatingAUser_StoresTheLastLoginAndNothingElse()
    {
        var phone = NewPhone();
        var user = User.Register(Guid.NewGuid(), phone, T0);
        await Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Add(user, default);
            return 0;
        });

        var loaded = (await Using(Host, services => services.GetRequiredService<IUserRepository>().Find(user.Id, default)))!;
        loaded.RecordLogin(T0.AddHours(3));
        await Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Update(loaded, default);
            return 0;
        });

        var reloaded = (await Using(Host, services => services.GetRequiredService<IUserRepository>().Find(user.Id, default)))!;
        reloaded.LastLoginAt.Should().Be(T0.AddHours(3));
        reloaded.CreatedAt.Should().Be(T0);
        reloaded.Phone.Should().Be(phone);
    }

    [Fact]
    public async Task AChallenge_RoundTripsWithEveryField()
    {
        var phone = NewPhone();
        var challenge = LoginChallenge.Issue(Guid.NewGuid(), phone, new string('c', 64), T0, TimeSpan.FromMinutes(5));
        await Using(Host, async services =>
        {
            await services.GetRequiredService<ILoginChallengeRepository>().Add(challenge, default);
            return 0;
        });

        var found = await Using(Host, services => services.GetRequiredService<ILoginChallengeRepository>().FindLatest(phone, default));

        found.Should().NotBeNull();
        found!.Id.Should().Be(challenge.Id);
        found.Phone.Should().Be(phone);
        found.CodeHash.Should().Be(new string('c', 64));
        found.CreatedAt.Should().Be(T0);
        found.ExpiresAt.Should().Be(T0.AddMinutes(5));
        found.FailedAttempts.Should().Be(0);
        found.ConsumedAt.Should().BeNull();
        found.LockedUntil.Should().BeNull();
    }

    [Fact]
    public async Task TheLatestChallenge_IsTheNewestOneOfThatPhoneOnly()
    {
        var phone = NewPhone();
        var other = NewPhone();
        var older = LoginChallenge.Issue(Guid.NewGuid(), phone, new string('1', 64), T0, TimeSpan.FromMinutes(5));
        var newer = LoginChallenge.Issue(Guid.NewGuid(), phone, new string('2', 64), T0.AddMinutes(2), TimeSpan.FromMinutes(5));
        var foreign = LoginChallenge.Issue(Guid.NewGuid(), other, new string('3', 64), T0.AddMinutes(9), TimeSpan.FromMinutes(5));
        await Using(Host, async services =>
        {
            var repository = services.GetRequiredService<ILoginChallengeRepository>();
            await repository.Add(newer, default);
            await repository.Add(older, default);
            await repository.Add(foreign, default);
            return 0;
        });

        var latest = await Using(Host, services => services.GetRequiredService<ILoginChallengeRepository>().FindLatest(phone, default));
        var none = await Using(Host, services => services.GetRequiredService<ILoginChallengeRepository>().FindLatest(NewPhone(), default));

        latest!.Id.Should().Be(newer.Id);
        none.Should().BeNull();
    }

    [Fact]
    public async Task TheRequestsSince_AreStrictlyAfterTheLimit_InOrder_AndOfThatPhoneOnly()
    {
        var phone = NewPhone();
        await Using(Host, async services =>
        {
            var repository = services.GetRequiredService<ILoginChallengeRepository>();
            foreach (var minutes in new[] { 30, 0, 10, 20 })
            {
                await repository.Add(
                    LoginChallenge.Issue(Guid.NewGuid(), phone, new string('4', 64), T0.AddMinutes(minutes), TimeSpan.FromMinutes(5)),
                    default);
            }

            await repository.Add(
                LoginChallenge.Issue(Guid.NewGuid(), NewPhone(), new string('5', 64), T0.AddMinutes(15), TimeSpan.FromMinutes(5)),
                default);
            return 0;
        });

        var since = await Using(
            Host,
            services => services.GetRequiredService<ILoginChallengeRepository>().CreatedSince(phone, T0.AddMinutes(10), default));

        since.Should().Equal(T0.AddMinutes(20), T0.AddMinutes(30));
    }

    [Fact]
    public async Task UpdatingAChallenge_StoresTheAttempts_TheConsumptionAndTheLock()
    {
        var phone = NewPhone();
        var challenge = LoginChallenge.Issue(Guid.NewGuid(), phone, new string('6', 64), T0, TimeSpan.FromMinutes(5));
        await Using(Host, async services =>
        {
            await services.GetRequiredService<ILoginChallengeRepository>().Add(challenge, default);
            return 0;
        });

        var loaded = (await Using(Host, services => services.GetRequiredService<ILoginChallengeRepository>().FindLatest(phone, default)))!;
        loaded.Verify(false, T0.AddSeconds(10), 1, TimeSpan.FromMinutes(15)).Should().Be(ChallengeVerification.Locked);
        await Using(Host, async services =>
        {
            await services.GetRequiredService<ILoginChallengeRepository>().Update(loaded, default);
            return 0;
        });

        var reloaded = (await Using(Host, services => services.GetRequiredService<ILoginChallengeRepository>().FindLatest(phone, default)))!;
        reloaded.FailedAttempts.Should().Be(1);
        reloaded.LockedUntil.Should().Be(T0.AddSeconds(10).AddMinutes(15));
        reloaded.CodeHash.Should().Be(new string('6', 64));
        reloaded.CreatedAt.Should().Be(T0);
    }

    [Fact]
    public async Task ASession_RoundTripsByTheHashOfItsToken()
    {
        var userId = await NewUserId();
        var family = Guid.NewGuid();
        var hash = Hash();
        var session = UserSession.Start(Guid.NewGuid(), userId, family, hash, T0, TimeSpan.FromDays(7));
        await Using(Host, async services =>
        {
            await services.GetRequiredService<ISessionRepository>().Add(session, default);
            return 0;
        });

        var found = await Using(Host, services => services.GetRequiredService<ISessionRepository>().FindByTokenHash(hash, default));
        var missing = await Using(Host, services => services.GetRequiredService<ISessionRepository>().FindByTokenHash(Hash(), default));

        found.Should().NotBeNull();
        found!.Id.Should().Be(session.Id);
        found.UserId.Should().Be(userId);
        found.FamilyId.Should().Be(family);
        found.CreatedAt.Should().Be(T0);
        found.ExpiresAt.Should().Be(T0.AddDays(7));
        found.RotatedAt.Should().BeNull();
        found.RevokedAt.Should().BeNull();
        missing.Should().BeNull();
    }

    [Fact]
    public async Task UpdatingASession_StoresTheRotation()
    {
        var userId = await NewUserId();
        var hash = Hash();
        await Using(Host, async services =>
        {
            await services.GetRequiredService<ISessionRepository>().Add(
                UserSession.Start(Guid.NewGuid(), userId, Guid.NewGuid(), hash, T0, TimeSpan.FromDays(7)), default);
            return 0;
        });

        var loaded = (await Using(Host, services => services.GetRequiredService<ISessionRepository>().FindByTokenHash(hash, default)))!;
        loaded.MarkRotated(T0.AddHours(1));
        await Using(Host, async services =>
        {
            await services.GetRequiredService<ISessionRepository>().Update(loaded, default);
            return 0;
        });

        var reloaded = (await Using(Host, services => services.GetRequiredService<ISessionRepository>().FindByTokenHash(hash, default)))!;
        reloaded.RotatedAt.Should().Be(T0.AddHours(1));
        reloaded.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task RevokingAFamily_EndsOnlyItsOpenSessions_AndKeepsTheEarlierRevocationTime()
    {
        var userId = await NewUserId();
        var family = Guid.NewGuid();
        var otherFamily = Guid.NewGuid();
        var (open, alreadyRevoked, foreign) = (Hash(), Hash(), Hash());
        await Using(Host, async services =>
        {
            var repository = services.GetRequiredService<ISessionRepository>();
            var revoked = UserSession.Start(Guid.NewGuid(), userId, family, alreadyRevoked, T0, TimeSpan.FromDays(7));
            revoked.Revoke(T0.AddMinutes(5));
            await repository.Add(UserSession.Start(Guid.NewGuid(), userId, family, open, T0, TimeSpan.FromDays(7)), default);
            await repository.Add(revoked, default);
            await repository.Add(UserSession.Start(Guid.NewGuid(), userId, otherFamily, foreign, T0, TimeSpan.FromDays(7)), default);
            return 0;
        });

        await Using(Host, async services =>
        {
            await services.GetRequiredService<ISessionRepository>().RevokeFamily(family, T0.AddHours(2), default);
            return 0;
        });

        async Task<UserSession> Load(string hash)
            => (await Using(Host, services => services.GetRequiredService<ISessionRepository>().FindByTokenHash(hash, default)))!;

        (await Load(open)).RevokedAt.Should().Be(T0.AddHours(2));
        (await Load(alreadyRevoked)).RevokedAt.Should().Be(T0.AddMinutes(5), "a revogação mais antiga não é sobrescrita");
        (await Load(foreign)).RevokedAt.Should().BeNull("outra família não é tocada");
    }

    [Fact]
    public async Task WhatIsWrittenInsideATransaction_DisappearsOnRollback_AndStaysOnCommit()
    {
        var rolledBack = NewPhone();
        var committed = NewPhone();

        await using (var scope = Host.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
            await work.Begin(default);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>()
                .Add(User.Register(Guid.NewGuid(), rolledBack, T0), default);
            await work.Rollback(default);
        }

        await using (var scope = Host.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
            await work.Begin(default);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>()
                .Add(User.Register(Guid.NewGuid(), committed, T0), default);
            await work.Commit(default);
        }

        (await Using(Host, services => services.GetRequiredService<IUserRepository>().FindByPhone(rolledBack, default))).Should().BeNull();
        (await Using(Host, services => services.GetRequiredService<IUserRepository>().FindByPhone(committed, default))).Should().NotBeNull();
    }

    [Fact]
    public async Task SeveralRepositoriesInTheSameTransaction_ShareItsFate()
    {
        var phone = NewPhone();
        var userId = Guid.NewGuid();
        var hash = Hash();

        await using (var scope = Host.CreateScope())
        {
            var work = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
            await work.Begin(default);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(User.Register(userId, phone, T0), default);
            await scope.ServiceProvider.GetRequiredService<ISessionRepository>().Add(
                UserSession.Start(Guid.NewGuid(), userId, Guid.NewGuid(), hash, T0, TimeSpan.FromDays(7)), default);
            await work.Rollback(default);
        }

        (await Using(Host, services => services.GetRequiredService<IUserRepository>().Find(userId, default))).Should().BeNull();
        (await Using(Host, services => services.GetRequiredService<ISessionRepository>().FindByTokenHash(hash, default))).Should().BeNull();
    }

    // 64 caracteres hexadecimais: o tamanho de um SHA-256, o que a coluna aceita.
    private static string Hash() => Convert.ToHexStringLower(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray());

    private async Task<Guid> NewUserId()
    {
        var id = Guid.NewGuid();
        await Using(Host, async services =>
        {
            await services.GetRequiredService<IUserRepository>().Add(User.Register(id, NewPhone(), T0), default);
            return 0;
        });
        return id;
    }

    // Atalhos para o repositório de usuários, cada chamada no escopo próprio de uma requisição.
    private Task OnUsers(Func<IUserRepository, Task> action)
        => Using(Host, async services =>
        {
            await action(services.GetRequiredService<IUserRepository>());
            return 0;
        });

    private Task<T> OnUsers<T>(Func<IUserRepository, Task<T>> action)
        => Using(Host, services => action(services.GetRequiredService<IUserRepository>()));

    private async Task<User> Registered(Guid id, DateTimeOffset at)
    {
        await OnUsers(repository => repository.Add(User.Register(id, NewPhone(), at), default));
        return (await Stored(id))!;
    }

    private Task<User?> Stored(Guid id) => OnUsers(repository => repository.Find(id, default));

    [Fact]
    public async Task AUserWithoutAProfile_RoundTripsWithNoNameAndNoRoles()
    {
        var found = await Registered(Guid.NewGuid(), T0);

        found.Name.Should().BeNull();
        found.Roles.Should().BeEmpty();
        found.TermsVersion.Should().BeNull();
        found.TermsAcceptedAt.Should().BeNull();
        found.IsProfileComplete.Should().BeFalse();
    }

    [Fact]
    public async Task TheProfile_RoundTripsThroughTheDatabase()
    {
        var user = await Registered(Guid.NewGuid(), T0);
        user.CompleteProfile(PersonName.Create("José da Silva").Value, UserRole.Professional, "rascunho-1", T0.AddMinutes(2));

        await OnUsers(repository => repository.UpdateProfile(user, default));
        var found = (await Stored(user.Id))!;

        found.Name!.Value.Should().Be("José da Silva");
        found.Roles.Should().Equal(UserRole.Professional);
        found.TermsVersion.Should().Be("rascunho-1");
        found.TermsAcceptedAt.Should().Be(T0.AddMinutes(2));
        found.IsProfileComplete.Should().BeTrue();
    }

    [Fact]
    public async Task TheNewName_RoundTripsThroughTheDatabase_AndTheRestOfTheProfileStays()
    {
        var user = await Registered(Guid.NewGuid(), T0);
        user.CompleteProfile(PersonName.Create("José da Silva").Value, UserRole.Professional, "rascunho-1", T0.AddMinutes(2));
        await OnUsers(repository => repository.UpdateProfile(user, default));

        var current = (await Stored(user.Id))!;
        current.Rename(PersonName.Create("José da Silva Neto").Value);
        await OnUsers(repository => repository.UpdateProfile(current, default));
        var found = (await Stored(user.Id))!;

        found.Name!.Value.Should().Be("José da Silva Neto");
        found.Roles.Should().Equal(UserRole.Professional);
        found.TermsVersion.Should().Be("rascunho-1");
        found.TermsAcceptedAt.Should().Be(T0.AddMinutes(2));
    }

    [Fact]
    public async Task ALoginRecordedFromAStaleCopy_DoesNotUndoTheProfile()
    {
        var id = Guid.NewGuid();
        var staleCopy = await Registered(id, T0);

        // O login leu o usuário antes de o cadastro ser concluído e grava depois dele.
        var profiled = (await Stored(id))!;
        profiled.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "v1", T0.AddMinutes(1));
        await OnUsers(repository => repository.UpdateProfile(profiled, default));
        staleCopy.RecordLogin(T0.AddMinutes(2));
        await OnUsers(repository => repository.Update(staleCopy, default));

        var found = (await Stored(id))!;
        found.LastLoginAt.Should().Be(T0.AddMinutes(2));
        found.Name!.Value.Should().Be("Maria Souza", "o login só grava o instante do login");
        found.Roles.Should().Equal(UserRole.Client);
        found.TermsVersion.Should().Be("v1");
    }

    [Fact]
    public async Task TheProfileSave_DoesNotRewriteTheLastLogin()
    {
        var id = Guid.NewGuid();
        var staleLogin = await Registered(id, T0);
        var later = (await Stored(id))!;
        later.RecordLogin(T0.AddHours(1));
        await OnUsers(repository => repository.Update(later, default));

        staleLogin.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "v1", T0.AddHours(2));
        await OnUsers(repository => repository.UpdateProfile(staleLogin, default));

        var found = (await Stored(id))!;
        found.LastLoginAt.Should().Be(T0.AddHours(1), "o cadastro só grava nome, papéis e aceite");
        found.Name!.Value.Should().Be("Maria Souza");
    }

    [Fact]
    public async Task ReadingTheUserForUpdate_BlocksAnotherTransactionUntilTheFirstEnds()
    {
        var id = Guid.NewGuid();
        await Registered(id, T0);

        await using var first = Host.CreateScope();
        await first.ServiceProvider.GetRequiredService<IAtomicWork>().Begin(default);
        var locked = await first.ServiceProvider.GetRequiredService<IUserRepository>().FindForUpdate(id, default);
        locked.Should().NotBeNull();

        await using var second = Host.CreateScope();
        await second.ServiceProvider.GetRequiredService<IAtomicWork>().Begin(default);
        var waiting = second.ServiceProvider.GetRequiredService<IUserRepository>().FindForUpdate(id, default);

        (await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromMilliseconds(800))) == waiting)
            .Should().BeFalse("o segundo precisa esperar a transação do primeiro");

        await first.ServiceProvider.GetRequiredService<IAtomicWork>().Commit(default);
        (await waiting.WaitAsync(TimeSpan.FromSeconds(10))).Should().NotBeNull();
        await second.ServiceProvider.GetRequiredService<IAtomicWork>().Rollback(default);
    }

    [Fact]
    public async Task ReadingAnUnknownUserForUpdate_IsNull()
    {
        var found = await OnUsers(repository => repository.FindForUpdate(Guid.NewGuid(), default));

        found.Should().BeNull();
    }
}
