using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.RequestLoginCode;

namespace Zelafy.UnitTests.Identity;

/// <summary>
/// O que muda no domínio só vale se o handler entregar a mudança ao repositório: sem isso, a tentativa errada,
/// o código consumido, o último acesso e a sessão trocada se perderiam no banco.
/// </summary>
public class IdentityPersistenceTests
{
    [Fact]
    public async Task AWrongCode_HandsTheCountedAttemptToTheRepository()
    {
        var world = new IdentityWorld();
        await world.RequestCode();

        await world.Confirm(IdentityWorldExtensions.WrongCode);

        var saved = world.Challenges.Updated.Should().ContainSingle().Subject;
        saved.FailedAttempts.Should().Be(1);
    }

    [Fact]
    public async Task AnAcceptedCode_HandsTheConsumedChallengeToTheRepository()
    {
        var world = new IdentityWorld();
        await world.RequestCode();

        await world.Confirm(world.LastSentCode);

        world.Challenges.Updated.Should().ContainSingle().Which.ConsumedAt.Should().Be(IdentityWorld.Start);
    }

    [Fact]
    public async Task AReturningUser_HasTheLastLoginSaved()
    {
        var world = new IdentityWorld();
        await world.SignIn();
        world.Users.Updated.Should().BeEmpty("o primeiro login cadastra, não atualiza");
        world.Clock.Advance(TimeSpan.FromMinutes(10));

        await world.SignIn();

        world.Users.Updated.Should().ContainSingle().Which.LastLoginAt.Should().Be(IdentityWorld.Start + TimeSpan.FromMinutes(10));
    }

    [Fact]
    public async Task ATokenRefresh_HandsTheRotatedSessionToTheRepository()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        await world.Refresh(session.Tokens.RefreshToken);

        var rotated = world.Sessions.Updated.Should().ContainSingle().Subject;
        rotated.RotatedAt.Should().Be(IdentityWorld.Start);
        world.Sessions.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task WhenTheLimitWasLoweredAfterTheRequests_TheWaitCountsFromTheRequestThatStillCounts()
    {
        // Três pedidos feitos com o limite em 3; depois o limite cai para 2. Só os 2 mais recentes contam,
        // então a liberação vem quando o mais antigo deles sair da janela de uma hora, e não o primeiro de todos.
        var world = new IdentityWorld();
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromMinutes(10));
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromMinutes(10));
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromMinutes(10));
        world.Otp.MaxRequestsPerHour = 2;

        var refused = await world.RequestCode();

        refused.Status.Should().Be(LoginCodeRequestStatus.TooManyRequests);
        refused.RetryAfterSeconds.Should().Be(40 * 60, "o segundo pedido (aos 10 min) sai da janela aos 70 min, e já se passaram 30");
    }

    [Fact]
    public async Task AWaitWithAFractionOfASecond_IsRoundedUp()
    {
        var world = new IdentityWorld();
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(59.5));

        var refused = await world.RequestCode();

        refused.Status.Should().Be(LoginCodeRequestStatus.WaitToResend);
        refused.RetryAfterSeconds.Should().Be(1);
    }

    [Theory]
    [InlineData(0.2, 1)]
    [InlineData(1.0, 1)]
    [InlineData(59.01, 60)]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    public void TheWait_IsAlwaysRoundedUpAndNeverNegative(double seconds, int expected)
    {
        RetryAfter.Seconds(TimeSpan.FromSeconds(seconds)).Should().Be(expected);
    }
}
