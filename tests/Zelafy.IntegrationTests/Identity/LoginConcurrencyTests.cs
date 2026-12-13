using Npgsql;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.SharedKernel.Results;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// As brechas que só aparecem com requisições simultâneas, contra um PostgreSQL de verdade: o mesmo código usado
/// muitas vezes ao mesmo tempo, o mesmo refresh token usado duas vezes e o pedido de código repetido. Sem o
/// bloqueio por celular e o FOR UPDATE do token, cada um destes testes falha.
/// </summary>
public class LoginConcurrencyTests(IdentityDatabase fixture) : IClassFixture<IdentityDatabase>
{
    private const int Parallel = 12;

    private IdentityHost Host => fixture.Host;

    private static async Task<T[]> InParallel<T>(int count, Func<int, Task<T>> action)
    {
        using var gate = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, count)
            .Select(index => Task.Run(
                async () =>
                {
                    gate.Wait();
                    return await action(index);
                }))
            .ToArray();
        gate.Set();
        return await Task.WhenAll(tasks);
    }

    private async Task<(string Formatted, string E164)> RequestedPhone()
    {
        var phone = TestPhones.New();
        var requested = await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        requested.Value.Status.Should().Be(LoginCodeRequestStatus.Sent);
        return phone;
    }

    private async Task<long> Count(string table, string e164)
        => await fixture.Database.Scalar<long>($"SELECT count(*) FROM identity.{table} WHERE phone = @phone", new NpgsqlParameter("phone", e164));

    [Fact]
    public async Task TheSameCodeRequestedManyTimesAtOnce_IsSentOnlyOnce()
    {
        var phone = TestPhones.New();

        var results = await InParallel(Parallel, _ => Host.Send(new RequestLoginCodeCommand(phone.Formatted)));

        results.Should().OnlyContain(result => result.IsSuccess);
        results.Count(result => result.Value.Status == LoginCodeRequestStatus.Sent).Should().Be(1);
        results.Count(result => result.Value.Status == LoginCodeRequestStatus.WaitToResend).Should().Be(Parallel - 1);
        Host.Sender.SentTo(phone.E164).Should().Be(1, "uma só mensagem de SMS sai, por mais pedidos que cheguem juntos");
        (await Count("login_challenges", phone.E164)).Should().Be(1);
    }

    [Fact]
    public async Task WrongCodesTriedAtOnce_CannotExceedTheAttemptLimit()
    {
        var phone = await RequestedPhone();
        var correct = Host.Sender.LastCodeFor(phone.E164);
        var wrong = correct == "000000" ? "111111" : "000000";

        var results = await InParallel(15, _ => Host.Send(new VerifyLoginCodeCommand(phone.Formatted, wrong)));

        results.Should().OnlyContain(result => result.IsSuccess);
        results.Count(result => result.Value.Status == LoginCodeVerificationStatus.Rejected).Should().Be(2);
        results.Count(result => result.Value.Status == LoginCodeVerificationStatus.Locked).Should().Be(13);
        var attempts = await fixture.Database.Scalar<int>(
            "SELECT failed_attempts FROM identity.login_challenges WHERE phone = @phone", new NpgsqlParameter("phone", phone.E164));
        attempts.Should().Be(3, "o limite vale para todas as tentativas juntas, não para cada uma");

        var right = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, correct));
        right.Value.Status.Should().Be(LoginCodeVerificationStatus.Locked, "nem o código certo passa durante a pausa");
    }

    [Fact]
    public async Task TheRightCodeUsedManyTimesAtOnce_OpensOneSessionOnly()
    {
        var phone = await RequestedPhone();
        var code = Host.Sender.LastCodeFor(phone.E164);

        var results = await InParallel(Parallel, _ => Host.Send(new VerifyLoginCodeCommand(phone.Formatted, code)));

        results.Should().OnlyContain(result => result.IsSuccess);
        results.Count(result => result.Value.Status == LoginCodeVerificationStatus.Accepted).Should().Be(1);
        results.Count(result => result.Value.Status == LoginCodeVerificationStatus.Expired).Should().Be(Parallel - 1);
        (await Count("users", phone.E164)).Should().Be(1);
        var sessions = await fixture.Database.Scalar<long>(
            "SELECT count(*) FROM identity.user_sessions s JOIN identity.users u ON u.id = s.user_id WHERE u.phone = @phone",
            new NpgsqlParameter("phone", phone.E164));
        sessions.Should().Be(1);
    }

    [Fact]
    public async Task TheSameRefreshTokenUsedManyTimesAtOnce_RotatesOnceAndThenRevokesTheWholeFamily()
    {
        var phone = await RequestedPhone();
        var login = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));
        var first = login.Value.Session!.Tokens.RefreshToken;

        var results = await InParallel(Parallel, _ => Host.Send(new RefreshSessionCommand(first)));

        results.Should().OnlyContain(result => result.IsSuccess);
        var winners = results.Where(result => result.Value.Status == SessionRefreshStatus.Refreshed).ToList();
        winners.Should().HaveCount(1);
        results.Count(result => result.Value.Status == SessionRefreshStatus.Rejected).Should().Be(Parallel - 1);

        var family = await fixture.Database.Scalar<long>(
            "SELECT count(*) FROM identity.user_sessions s JOIN identity.users u ON u.id = s.user_id WHERE u.phone = @phone",
            new NpgsqlParameter("phone", phone.E164));
        family.Should().Be(2, "uma sessão original e uma só sessão nova, por mais tentativas que cheguem juntas");

        // Cada tentativa perdedora reaproveitou um token já usado: a família inteira acaba revogada, inclusive o token novo.
        var open = await fixture.Database.Scalar<long>(
            "SELECT count(*) FROM identity.user_sessions s JOIN identity.users u ON u.id = s.user_id "
            + "WHERE u.phone = @phone AND s.revoked_at IS NULL",
            new NpgsqlParameter("phone", phone.E164));
        open.Should().Be(0);
        var winnerToken = winners[0].Value.Tokens!.RefreshToken;
        (await Host.Send(new RefreshSessionCommand(winnerToken))).Value.Status.Should().Be(SessionRefreshStatus.Rejected);
    }

    [Fact]
    public async Task DifferentPhonesAtOnce_DoNotBlockEachOther()
    {
        var phones = Enumerable.Range(0, 8).Select(_ => TestPhones.New()).ToArray();

        var results = await InParallel(phones.Length, index => Host.Send(new RequestLoginCodeCommand(phones[index].Formatted)));

        results.Should().OnlyContain(result => result.IsSuccess && result.Value.Status == LoginCodeRequestStatus.Sent);
        phones.Should().OnlyContain(phone => Host.Sender.SentTo(phone.E164) == 1);
    }
}
