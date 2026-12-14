using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>Um banco migrado só destes testes: o teto de SMS conta os desafios do banco inteiro, então não pode dividi-lo.</summary>
public sealed class SmsCapacityDatabase : IAsyncLifetime
{
    internal static readonly IReadOnlyDictionary<string, string?> Caps = new Dictionary<string, string?>
    {
        ["Identity:Otp:MaxSmsPerHour"] = "5",
        ["Identity:Otp:MaxSmsPerDay"] = "8",
    };

    public TestDatabase Database { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.Create();
        await using var host = await IdentityHost.Migrated(Database.ConnectionString);
    }

    public async Task DisposeAsync() => await Database.DisposeAsync();

    /// <summary>Esvazia os desafios: cada teste começa com o teto zerado.</summary>
    public async Task Reset() => await Database.Execute("DELETE FROM identity.login_challenges");

    internal IdentityHost NewHost(CapturingOtpSender sender, IReadOnlyDictionary<string, string?>? caps = null)
        => IdentityHost.For(Database.ConnectionString, settings: caps ?? Caps, sender: sender);
}

/// <summary>
/// O teto global de SMS contra um PostgreSQL de verdade: a contagem por data, a trava de envio, a recusa e, o que só
/// aparece com pedidos simultâneos, que o teto não é furado nem com o envio demorando.
/// </summary>
public class SmsCapacityTests(SmsCapacityDatabase fixture) : IClassFixture<SmsCapacityDatabase>
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static async Task<T> Using<T>(IdentityHost host, Func<IServiceProvider, Task<T>> body)
    {
        await using var scope = host.CreateScope();
        return await body(scope.ServiceProvider);
    }

    /// <summary>Um desafio já gravado, de um celular novo, criado há <paramref name="ago"/>: um SMS que já saiu.</summary>
    private static async Task<DateTimeOffset> Issued(IdentityHost host, TimeSpan ago)
    {
        // Milissegundos inteiros: o banco guarda microssegundos e o teste não depende de arredondamento.
        var at = new DateTimeOffset(Now.Ticks - (Now.Ticks % TimeSpan.TicksPerMillisecond), TimeSpan.Zero) - ago;
        var phone = PhoneNumber.Create(TestPhones.New().Formatted).Value;
        var challenge = LoginChallenge.Issue(Guid.CreateVersion7(at), phone, new string('a', 64), at, TimeSpan.FromMinutes(5));
        await Using(host, async services =>
        {
            await services.GetRequiredService<ILoginChallengeRepository>().Add(challenge, default);
            return 0;
        });
        return at;
    }

    /// <summary>Uma requisição em andamento: o escopo e a transação abertos, com o repositório de desafios na mão.</summary>
    private sealed class OpenRequest(AsyncServiceScope scope) : IAsyncDisposable
    {
        public IAtomicWork Work => scope.ServiceProvider.GetRequiredService<IAtomicWork>();

        public ILoginChallengeRepository Challenges => scope.ServiceProvider.GetRequiredService<ILoginChallengeRepository>();

        public static async Task<OpenRequest> Begin(IdentityHost host)
        {
            var request = new OpenRequest(host.CreateScope());
            await request.Work.Begin(default);
            return request;
        }

        public ValueTask DisposeAsync() => scope.DisposeAsync();
    }

    private async Task<long> Stored() => await fixture.Database.Scalar<long>("SELECT count(*) FROM identity.login_challenges");

    [Fact]
    public async Task TheNewestInstants_ComeNewestFirst_LimitedAndOnlyAfterTheGivenMoment()
    {
        await fixture.Reset();
        await using var host = fixture.NewHost(new CapturingOtpSender());
        foreach (var minutes in new[] { 50, 40, 30, 20, 10 })
        {
            await Issued(host, TimeSpan.FromMinutes(minutes));
        }

        var all = await Using(host, s => s.GetRequiredService<ILoginChallengeRepository>().NewestCreatedSince(Now - TimeSpan.FromHours(1), 10, default));
        var limited = await Using(host, s => s.GetRequiredService<ILoginChallengeRepository>().NewestCreatedSince(Now - TimeSpan.FromHours(1), 3, default));
        var recent = await Using(host, s => s.GetRequiredService<ILoginChallengeRepository>().NewestCreatedSince(Now - TimeSpan.FromMinutes(25), 10, default));

        all.Should().HaveCount(5).And.BeInDescendingOrder();
        limited.Should().HaveCount(3).And.BeInDescendingOrder();
        limited.Should().Equal(all.Take(3));
        recent.Should().HaveCount(2, "só os de 20 e 10 minutos atrás são depois do limite");
        (await Using(host, s => s.GetRequiredService<ILoginChallengeRepository>().NewestCreatedSince(Now + TimeSpan.FromHours(1), 10, default)))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task AnInstantEqualToTheLimit_IsNotCounted_AndOneMillisecondBeforeIs()
    {
        await fixture.Reset();
        await using var host = fixture.NewHost(new CapturingOtpSender());
        var at = await Issued(host, TimeSpan.FromMinutes(10));

        var atTheLimit = await Using(host, s => s.GetRequiredService<ILoginChallengeRepository>().NewestCreatedSince(at, 10, default));
        var justBefore = await Using(
            host,
            s => s.GetRequiredService<ILoginChallengeRepository>().NewestCreatedSince(at - TimeSpan.FromMilliseconds(1), 10, default));

        atTheLimit.Should().BeEmpty("quem foi criado exatamente no limite da janela já saiu dela");
        justBefore.Should().ContainSingle().Which.Should().Be(at);
    }

    [Fact]
    public async Task TheCreatedAtIndex_ExistsForTheGlobalCount()
    {
        var index = await fixture.Database.Scalar<string>(
            "SELECT indexdef FROM pg_indexes WHERE schemaname = 'identity' AND tablename = 'login_challenges' "
            + "AND indexname = 'ix_login_challenges_created_at'");

        index.Should().NotBeNull().And.Contain("(created_at)");
    }

    [Fact]
    public async Task TheSendingLock_IsExclusiveUntilTheTransactionEnds_AndThenPassesOn()
    {
        await using var host = fixture.NewHost(new CapturingOtpSender());
        await using var first = await OpenRequest.Begin(host);
        await using var second = await OpenRequest.Begin(host);

        (await first.Challenges.TryLockSending(TimeSpan.Zero, default)).Should().BeTrue();

        var waited = Stopwatch.StartNew();
        (await second.Challenges.TryLockSending(TimeSpan.FromMilliseconds(200), default)).Should().BeFalse();
        waited.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(190), "esperou o prazo inteiro pela vez")
            .And.BeLessThan(TimeSpan.FromSeconds(3));

        await first.Work.Commit(default);

        (await second.Challenges.TryLockSending(TimeSpan.Zero, default)).Should().BeTrue("a trava passa adiante quando a transação termina");
        await second.Work.Rollback(default);
    }

    [Fact]
    public async Task TheSendingLock_IsReleasedWhenTheTransactionIsRolledBack()
    {
        await using var host = fixture.NewHost(new CapturingOtpSender());
        await using var first = await OpenRequest.Begin(host);
        await using var second = await OpenRequest.Begin(host);

        (await first.Challenges.TryLockSending(TimeSpan.Zero, default)).Should().BeTrue();
        await first.Work.Rollback(default);

        (await second.Challenges.TryLockSending(TimeSpan.Zero, default)).Should().BeTrue();
        await second.Work.Rollback(default);
    }

    [Fact]
    public async Task WithTheHourlyCapReached_AnyPhoneIsRefused_AndNothingIsSentOrStored()
    {
        await fixture.Reset();
        var sender = new CapturingOtpSender();
        await using var host = fixture.NewHost(sender);
        for (var request = 0; request < 5; request++)
        {
            (await host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted))).Value.Status
                .Should().Be(LoginCodeRequestStatus.Sent);
        }

        var refused = await host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted));

        refused.IsSuccess.Should().BeTrue();
        refused.Value.Status.Should().Be(LoginCodeRequestStatus.HourlySmsLimitReached);
        refused.Value.RetryAfterSeconds.Should().BeInRange(3590, 3600);
        sender.Total.Should().Be(5);
        (await Stored()).Should().Be(5);
    }

    [Fact]
    public async Task WithTheDailyCapReached_AnyPhoneIsRefused_UntilTheOldestLeavesTheDay()
    {
        await fixture.Reset();
        var sender = new CapturingOtpSender();
        await using var host = fixture.NewHost(sender);
        for (var request = 0; request < 8; request++)
        {
            await Issued(host, TimeSpan.FromHours(2) + TimeSpan.FromMinutes(request));
        }

        var refused = await host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted));

        refused.Value.Status.Should().Be(LoginCodeRequestStatus.DailySmsLimitReached);
        refused.Value.RetryAfterSeconds.Should().BeInRange((21 * 3600) + (53 * 60) - 5, (21 * 3600) + (53 * 60) + 5, "o mais antigo é de 2 h 07 min atrás: faltam 21 h 53 min para ele sair do dia");
        sender.Total.Should().Be(0);
        (await Stored()).Should().Be(8);
    }

    [Fact]
    public async Task ASendThatFails_LeavesNoTraceInTheCap()
    {
        await fixture.Reset();
        var sender = new CapturingOtpSender();
        await using var host = fixture.NewHost(sender, new Dictionary<string, string?>
        {
            ["Identity:Otp:MaxSmsPerHour"] = "1",
            ["Identity:Otp:MaxSmsPerDay"] = "8",
        });
        var failing = TestPhones.New();
        sender.FailFor(failing.E164);

        var failed = await host.Send(new RequestLoginCodeCommand(failing.Formatted));
        var next = await host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted));

        failed.IsFailure.Should().BeTrue();
        (await Stored()).Should().Be(1, "só o SMS que saiu; o desafio do envio que falhou foi desfeito");
        next.Value.Status.Should().Be(LoginCodeRequestStatus.Sent, "a vaga do envio que falhou continua livre");
    }

    [Fact]
    public async Task ManyRequestsAtOnce_NeverSendMoreThanTheCap_AndSendOneAtATime()
    {
        await fixture.Reset();
        var sender = new CapturingOtpSender { Delay = TimeSpan.FromMilliseconds(40) };
        await using var host = fixture.NewHost(sender);

        var results = await ConcurrentRequests.InParallel(20, _ => host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted)));

        results.Should().OnlyContain(result => result.IsSuccess);
        results.Count(result => result.Value.Status == LoginCodeRequestStatus.Sent).Should().Be(5, "o teto da hora vale para todos juntos");
        results.Where(result => result.Value.Status != LoginCodeRequestStatus.Sent).Should().OnlyContain(
            result => result.Value.Status == LoginCodeRequestStatus.HourlySmsLimitReached || result.Value.Status == LoginCodeRequestStatus.SmsBusy);
        sender.Total.Should().Be(5);
        (await Stored()).Should().Be(5);
        sender.MostAtOnce.Should().Be(1, "a trava global deixa um envio de cada vez: é o que faz o teto valer");
    }

    [Fact]
    public async Task WhenAnotherRequestHoldsTheLongerThanTheTurnWait_TheRequestIsBusy_AndNothingIsLost()
    {
        await fixture.Reset();
        var sender = new CapturingOtpSender();
        await using var host = fixture.NewHost(sender);
        await using var holder = await OpenRequest.Begin(host);
        (await holder.Challenges.TryLockSending(TimeSpan.Zero, default)).Should().BeTrue();

        var waited = Stopwatch.StartNew();
        var busy = await host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted));
        waited.Stop();

        busy.Value.Status.Should().Be(LoginCodeRequestStatus.SmsBusy);
        busy.Value.RetryAfterSeconds.Should().Be(5);
        waited.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2.9)).And.BeLessThan(TimeSpan.FromSeconds(10));
        sender.Total.Should().Be(0);

        await holder.Work.Rollback(default);
        (await host.Send(new RequestLoginCodeCommand(TestPhones.New().Formatted))).Value.Status.Should().Be(LoginCodeRequestStatus.Sent);
    }
}

/// <summary>A API inteira com tetos baixos, sobre um banco só destes testes: a resposta 503, o log e a ordem das recusas.</summary>
public sealed class SmsCapacityApiFixture : IdentityApiFixture
{
    protected override IReadOnlyDictionary<string, string?>? Settings { get; } = new Dictionary<string, string?>
    {
        ["Identity:Otp:MaxSmsPerHour"] = "2",
        ["Identity:Otp:MaxSmsPerDay"] = "3",
    };
}

public class SmsCapacityApiTests(SmsCapacityApiFixture fixture) : IClassFixture<SmsCapacityApiFixture>
{
    private IdentityApiFactory Factory => fixture.Factory;

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private LoginClient NewClient() => LoginClient.For(Factory);

    [Fact]
    public async Task OverTheCap_TheApiAnswers503WithTheCodeTheWaitAndNoStore_AndNeverTheNumber()
    {
        await fixture.Database.Execute("DELETE FROM identity.login_challenges");
        var client = NewClient();
        (await client.RequestCode(TestPhones.New().Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.RequestCode(TestPhones.New().Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
        var phone = TestPhones.New();

        var response = await client.RequestCode(phone.Formatted);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        ApiJson.Code(body).Should().Be("identity.sms.limit_reached");
        var wait = body.GetProperty("retryAfterSeconds").GetInt32();
        wait.Should().BeInRange(3590, 3600);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(wait));
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetRawText().Should().NotContain(phone.E164[^8..]);
        Factory.Sender.SentTo(phone.E164).Should().Be(0);
    }

    [Fact]
    public async Task TheRefusal_IsLoggedAsAWarningWithTheReasonOnly()
    {
        await fixture.Database.Execute("DELETE FROM identity.login_challenges");
        var client = NewClient();
        await client.RequestCode(TestPhones.New().Formatted);
        await client.RequestCode(TestPhones.New().Formatted);
        var phone = TestPhones.New();
        var before = Factory.Logs.Events.Count;

        await client.RequestCode(phone.Formatted);

        var refusals = Factory.Logs.Events.Skip(before)
            .Where(logEvent => logEvent.Text("SourceContext") == "Zelafy.Api.Endpoints.Auth.AuthEndpoints" && logEvent.Properties.ContainsKey("Reason"))
            .ToList();
        var refusal = refusals.Should().ContainSingle().Subject;
        refusal.Level.Should().Be(Serilog.Events.LogEventLevel.Warning);
        refusal.Text("Reason").Should().Be("hour");
        Factory.Logs.Events.Skip(before).Select(LogEventExtensions.Json)
            .Should().OnlyContain(json => !json.Contains(phone.E164) && !json.Contains(phone.Formatted));
    }

    [Fact]
    public async Task APhoneThatMustWait_IsToldSo_EvenWhenTheCapIsReached()
    {
        await fixture.Database.Execute("DELETE FROM identity.login_challenges");
        var client = NewClient();
        var phone = TestPhones.New();
        (await client.RequestCode(phone.Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.RequestCode(TestPhones.New().Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);

        var again = await client.RequestCode(phone.Formatted);

        again.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        ApiJson.Code(await Json(again)).Should().Be("identity.code.wait_to_resend");
    }

    [Fact]
    public async Task AnInvalidPhone_IsStill400_EvenWhenTheCapIsReached()
    {
        await fixture.Database.Execute("DELETE FROM identity.login_challenges");
        var client = NewClient();
        await client.RequestCode(TestPhones.New().Formatted);
        await client.RequestCode(TestPhones.New().Formatted);

        var response = await client.RequestCode("123");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OnceTheOldestSmsLeavesTheHour_TheRequestsGoThroughAgain()
    {
        await fixture.Database.Execute("DELETE FROM identity.login_challenges");
        var client = NewClient();
        await client.RequestCode(TestPhones.New().Formatted);
        await client.RequestCode(TestPhones.New().Formatted);
        (await client.RequestCode(TestPhones.New().Formatted)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        // Faz os dois SMS parecerem de mais de uma hora atrás: a hora fica livre (o dia, com limite 3, também).
        await fixture.Database.Execute("UPDATE identity.login_challenges SET created_at = created_at - interval '61 minutes'");

        (await client.RequestCode(TestPhones.New().Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
