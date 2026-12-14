using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class RequestLoginCodeHandlerTests
{
    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;

    [Fact]
    public async Task TheFirstRequest_SendsTheCodeAndStoresOnlyItsHash()
    {
        var world = new IdentityWorld();

        var request = await world.RequestCode();

        request.Status.Should().Be(LoginCodeRequestStatus.Sent);
        request.RetryAfterSeconds.Should().Be(60);
        request.MaskedPhone.Should().Be("(47) 9****-4567");
        world.Sender.Sent.Should().ContainSingle().Which.Should().Be(new SentCode(Phone, "111111"));

        var challenge = world.Challenges.Items.Should().ContainSingle().Subject;
        challenge.CodeHash.Should().Be(world.Codes.Hash(Phone, "111111"));
        challenge.CodeHash.Should().NotBe("111111");
        challenge.ExpiresAt.Should().Be(IdentityWorld.Start + TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task ARequestBeforeTheInterval_WaitsAndSendsNothing()
    {
        var world = new IdentityWorld();
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(20));

        var request = await world.RequestCode();

        request.Status.Should().Be(LoginCodeRequestStatus.WaitToResend);
        request.RetryAfterSeconds.Should().Be(40);
        world.Sender.Sent.Should().HaveCount(1);
        world.Challenges.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task ARequestAfterTheInterval_SendsANewCode()
    {
        var world = new IdentityWorld();
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(60));

        var request = await world.RequestCode();

        request.Status.Should().Be(LoginCodeRequestStatus.Sent);
        world.Sender.Sent.Select(sent => sent.Code).Should().Equal("111111", "222222");
        world.Challenges.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task AfterTheLimitPerHour_TheRequestIsRefusedUntilTheOldestLeavesTheWindow()
    {
        var world = new IdentityWorld();
        await RequestThreeCodes(world);

        var refused = await world.RequestCode();

        refused.Status.Should().Be(LoginCodeRequestStatus.TooManyRequests);
        refused.RetryAfterSeconds.Should().Be(3600 - 183);
        world.Sender.Sent.Should().HaveCount(3);

        world.Clock.Advance(TimeSpan.FromSeconds(3600 - 183));
        (await world.RequestCode()).Status.Should().Be(LoginCodeRequestStatus.Sent);
    }

    [Fact]
    public async Task EachSentCode_SaysHowManyMoreRequestsFitInTheHour()
    {
        var world = new IdentityWorld();

        var first = await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(61));
        var second = await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(61));
        var third = await world.RequestCode();

        // O limite é de 3 por hora: depois do primeiro sobram 2, depois do terceiro nenhum.
        new[] { first, second, third }.Select(request => request.RequestsLeft).Should().Equal(2, 1, 0);
    }

    [Fact]
    public async Task TheRequestsLeft_FollowTheConfiguredLimit()
    {
        var world = new IdentityWorld();
        world.Otp.MaxRequestsPerHour = 5;

        var request = await world.RequestCode();

        request.RequestsLeft.Should().Be(4);
    }

    [Fact]
    public async Task ARefusedRequest_ReportsNoRequestsLeft()
    {
        var world = new IdentityWorld();
        await world.RequestCode();

        var refused = await world.RequestCode();

        refused.Status.Should().Be(LoginCodeRequestStatus.WaitToResend);
        refused.RequestsLeft.Should().Be(0);
    }

    [Fact]
    public async Task TheLimitPerHour_IsConfigurable()
    {
        var world = new IdentityWorld();
        world.Otp.MaxRequestsPerHour = 1;
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(61));

        (await world.RequestCode()).Status.Should().Be(LoginCodeRequestStatus.TooManyRequests);
    }

    [Fact]
    public async Task APhoneInPause_IsToldHowLongToWait()
    {
        var world = new IdentityWorld();
        await world.LockThePhone();
        world.Clock.Advance(TimeSpan.FromMinutes(1));

        var request = await world.RequestCode();

        request.Status.Should().Be(LoginCodeRequestStatus.Locked);
        request.RetryAfterSeconds.Should().Be(14 * 60);
        world.Sender.Sent.Should().HaveCount(1);
    }

    [Fact]
    public async Task WhenThePauseEnds_ANewCodeCanBeRequested()
    {
        var world = new IdentityWorld();
        await world.LockThePhone();
        world.Clock.Advance(TimeSpan.FromMinutes(15));

        (await world.RequestCode()).Status.Should().Be(LoginCodeRequestStatus.Sent);
    }

    [Fact]
    public async Task TheLimits_CountTheSamePhoneWrittenInDifferentWays()
    {
        var world = new IdentityWorld();
        await world.RequestCode("(47) 99123-4567");

        var request = await world.RequestCode("+55 47 991234567");

        request.Status.Should().Be(LoginCodeRequestStatus.WaitToResend);
    }

    [Fact]
    public async Task APhoneThatAlreadyHasAnAccount_GetsTheSameAnswerAsANewOne()
    {
        var newPhone = new IdentityWorld();
        var knownPhone = new IdentityWorld();
        await knownPhone.SignIn();
        knownPhone.Clock.Advance(TimeSpan.FromMinutes(2));

        var forNew = await newPhone.RequestCode();
        var forKnown = await knownPhone.RequestCode();

        // A resposta não revela se há conta: só o que o próprio celular já gastou da hora muda, e isso vale para qualquer um
        // (quem já tem conta pediu um código para entrar antes, então sobra um pedido a menos).
        forKnown.Should().BeEquivalentTo(forNew, options => options.Excluding(request => request.RequestsLeft));
        forNew.RequestsLeft.Should().Be(2);
        forKnown.RequestsLeft.Should().Be(1);
    }

    [Fact]
    public async Task TheConfiguredLifetimeAndIntervalAreUsed()
    {
        var world = new IdentityWorld();
        world.Otp.CodeLifetime = TimeSpan.FromMinutes(2);
        world.Otp.ResendInterval = TimeSpan.FromSeconds(30);

        var request = await world.RequestCode();

        request.RetryAfterSeconds.Should().Be(30);
        world.Challenges.Items.Single().ExpiresAt.Should().Be(IdentityWorld.Start + TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task AnInvalidPhone_FailsWithoutSendingOrStoringAnything()
    {
        var world = new IdentityWorld();

        var result = await world.RequestHandler().Handle(new RequestLoginCodeCommand("123"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.InvalidPhone);
        world.Sender.Sent.Should().BeEmpty();
        world.Challenges.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task WhenTheSenderFails_TheRequestFailsWithTheSendersError()
    {
        var world = new IdentityWorld();
        world.Sender.Outcome = Zelafy.SharedKernel.Results.Result.Failure(IdentityErrors.OtpSendFailed);

        var result = await world.RequestHandler().Handle(new RequestLoginCodeCommand(IdentityWorld.Phone), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.OtpSendFailed);
    }

    private static async Task RequestThreeCodes(IdentityWorld world)
    {
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(61));
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(61));
        await world.RequestCode();
        world.Clock.Advance(TimeSpan.FromSeconds(61));
    }
}
