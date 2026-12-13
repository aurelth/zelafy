using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>O fluxo do login pelos handlers, com a transação do pipeline e o banco de verdade.</summary>
public class IdentityHandlersOnPostgresTests(IdentityDatabase fixture) : IClassFixture<IdentityDatabase>
{
    private IdentityHost Host => fixture.Host;

    private static NpgsqlParameter Phone(string e164) => new("phone", e164);

    private async Task<long> Challenges(string e164)
        => await fixture.Database.Scalar<long>("SELECT count(*) FROM identity.login_challenges WHERE phone = @phone", Phone(e164));

    [Fact]
    public async Task TheFullLogin_RequestsTheCode_VerifiesIt_AndReadsTheCurrentUser()
    {
        var phone = TestPhones.New();

        var requested = await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var verified = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));
        var me = await Host.Ask(new GetCurrentUserQuery(verified.Value.Session!.UserId));

        requested.Value.Status.Should().Be(LoginCodeRequestStatus.Sent);
        verified.Value.Status.Should().Be(LoginCodeVerificationStatus.Accepted);
        verified.Value.Session!.IsNewUser.Should().BeTrue();
        verified.Value.Session.Tokens.AccessToken.Should().NotBeNullOrWhiteSpace();
        verified.Value.Session.Tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();
        me.IsSuccess.Should().BeTrue();
        me.Value.MaskedPhone.Should().NotContain(phone.E164[^8..]);
    }

    [Fact]
    public async Task ALaterLogin_OfTheSamePhone_IsNotANewUser_AndKeepsTheSameUser()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var first = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));

        // Um segundo código só sai depois da espera de reenvio: o teste a zera pelo banco, como se o tempo tivesse passado.
        await fixture.Database.Execute(
            "UPDATE identity.login_challenges SET created_at = created_at - interval '2 hours', expires_at = expires_at - interval '2 hours' "
            + $"WHERE phone = '{phone.E164}'");
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var second = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));

        second.Value.Status.Should().Be(LoginCodeVerificationStatus.Accepted);
        second.Value.Session!.IsNewUser.Should().BeFalse();
        second.Value.Session.UserId.Should().Be(first.Value.Session!.UserId);
    }

    [Fact]
    public async Task AFailedSend_UndoesTheChallenge_SoNothingIsLeftBehind()
    {
        var phone = TestPhones.New();
        Host.Sender.FailFor(phone.E164);

        var result = await Host.Send(new RequestLoginCodeCommand(phone.Formatted));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.OtpSendFailed);
        (await Challenges(phone.E164)).Should().Be(0, "sem SMS enviado, o pedido não conta para o limite nem deixa código para trás");
    }

    [Fact]
    public async Task AWrongCode_IsStillRecorded_EvenThoughTheAnswerIsASuccess()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var correct = Host.Sender.LastCodeFor(phone.E164);

        var wrong = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, correct == "123456" ? "654321" : "123456"));

        wrong.Value.Status.Should().Be(LoginCodeVerificationStatus.Rejected);
        wrong.Value.AttemptsLeft.Should().Be(2);
        var attempts = await fixture.Database.Scalar<int>(
            "SELECT failed_attempts FROM identity.login_challenges WHERE phone = @phone", Phone(phone.E164));
        attempts.Should().Be(1, "a transação confirma a tentativa errada: é ela que sustenta o bloqueio");
    }

    [Fact]
    public async Task TheLockAfterThreeWrongCodes_SurvivesInTheDatabase()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var correct = Host.Sender.LastCodeFor(phone.E164);
        var wrong = correct == "123456" ? "654321" : "123456";

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, wrong));
        }

        var locked = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, correct));
        var request = await Host.Send(new RequestLoginCodeCommand(phone.Formatted));

        locked.Value.Status.Should().Be(LoginCodeVerificationStatus.Locked);
        locked.Value.RetryAfterSeconds.Should().BeGreaterThan(0);
        request.Value.Status.Should().Be(LoginCodeRequestStatus.Locked, "pedir outro código não é um jeito de fugir da pausa");
        Host.Sender.SentTo(phone.E164).Should().Be(1);
    }

    [Fact]
    public async Task TheRequestsPerHourLimit_BlocksTheFourthCode()
    {
        var phone = TestPhones.New();
        for (var request = 0; request < 3; request++)
        {
            (await Host.Send(new RequestLoginCodeCommand(phone.Formatted))).Value.Status.Should().Be(LoginCodeRequestStatus.Sent);
            await fixture.Database.Execute(
                "UPDATE identity.login_challenges SET created_at = created_at - interval '5 minutes' "
                + $"WHERE phone = '{phone.E164}'");
        }

        var fourth = await Host.Send(new RequestLoginCodeCommand(phone.Formatted));

        fourth.Value.Status.Should().Be(LoginCodeRequestStatus.TooManyRequests);
        fourth.Value.RetryAfterSeconds.Should().BeGreaterThan(0);
        Host.Sender.SentTo(phone.E164).Should().Be(3);
    }

    [Fact]
    public async Task TheRefresh_RotatesTheToken_AndTheOldOneStopsWorkingAndRevokesTheFamily()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var login = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));
        var original = login.Value.Session!.Tokens.RefreshToken;

        var rotated = await Host.Send(new RefreshSessionCommand(original));
        var reused = await Host.Send(new RefreshSessionCommand(original));
        var latest = await Host.Send(new RefreshSessionCommand(rotated.Value.Tokens!.RefreshToken));

        rotated.Value.Status.Should().Be(SessionRefreshStatus.Refreshed);
        rotated.Value.Tokens!.RefreshToken.Should().NotBe(original);
        reused.Value.Status.Should().Be(SessionRefreshStatus.Rejected);
        latest.Value.Status.Should().Be(SessionRefreshStatus.Rejected, "o reuso de um token antigo derruba a família inteira, a legítima também");
    }

    [Fact]
    public async Task AnUnknownRefreshToken_IsRejectedWithoutRevokingAnything()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var login = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));

        var unknown = await Host.Send(new RefreshSessionCommand("token-que-nunca-existiu"));
        var still = await Host.Send(new RefreshSessionCommand(login.Value.Session!.Tokens.RefreshToken));

        unknown.Value.Status.Should().Be(SessionRefreshStatus.Rejected);
        still.Value.Status.Should().Be(SessionRefreshStatus.Refreshed);
    }

    [Fact]
    public async Task TheLogout_RevokesTheFamily_AndRepeatingItIsHarmless()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var login = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, Host.Sender.LastCodeFor(phone.E164)));
        var token = login.Value.Session!.Tokens.RefreshToken;

        var out1 = await Host.Send(new LogoutCommand(token));
        var out2 = await Host.Send(new LogoutCommand(token));
        var unknown = await Host.Send(new LogoutCommand("token-que-nunca-existiu"));
        var afterwards = await Host.Send(new RefreshSessionCommand(token));

        out1.IsSuccess.Should().BeTrue();
        out2.IsSuccess.Should().BeTrue();
        unknown.IsSuccess.Should().BeTrue();
        afterwards.Value.Status.Should().Be(SessionRefreshStatus.Rejected);
    }

    [Fact]
    public async Task AnUnknownUser_IsNotFoundByTheCurrentUserQuery()
    {
        var result = await Host.Ask(new GetCurrentUserQuery(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.SessionInvalid);
    }

    [Fact]
    public async Task NothingSensitive_EndsUpInTheLogs()
    {
        var phone = TestPhones.New();
        await Host.Send(new RequestLoginCodeCommand(phone.Formatted));
        var code = Host.Sender.LastCodeFor(phone.E164);
        var login = await Host.Send(new VerifyLoginCodeCommand(phone.Formatted, code));
        await Host.Send(new RefreshSessionCommand(login.Value.Session!.Tokens.RefreshToken));

        var text = string.Join('\n', Host.Logs.Records.Select(record => record.Message + record.Exception));

        text.Should().NotContain(phone.E164).And.NotContain(phone.Formatted);
        text.Should().NotContain(login.Value.Session!.Tokens.AccessToken).And.NotContain(login.Value.Session.Tokens.RefreshToken);
        System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{code}\b").Should().BeFalse("o código de login não vai para o log");
        text.Should().NotContain(fixture.Database.Password);
    }
}
