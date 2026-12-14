using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

/// <summary>
/// O teto global de SMS: quantos códigos o sistema inteiro envia por hora e por dia, não por celular. Protege o gasto
/// do provedor contra quem pede códigos para muitos números. Cada teste usa celulares diferentes, para o limite de
/// cada celular nunca ser o que recusa.
/// </summary>
public class SmsCapacityTests
{
    private static string Number(int index) => $"(47) 9{index:D4}-0000";

    /// <summary>Um SMS já enviado, num instante que o teste escolhe, por um celular qualquer.</summary>
    private static void Sent(IdentityWorld world, TimeSpan ago, int phone = 9000)
    {
        var at = IdentityWorld.Start - ago;
        var number = PhoneNumber.Create(Number(phone)).Value;
        world.Challenges.Items.Add(LoginChallenge.Issue(Guid.CreateVersion7(at), number, "hash", at, TimeSpan.FromMinutes(5)));
    }

    private static IdentityWorld WorldWith(int perHour, int perDay)
    {
        var world = new IdentityWorld();
        world.Otp.MaxSmsPerHour = perHour;
        world.Otp.MaxSmsPerDay = perDay;
        return world;
    }

    [Fact]
    public async Task TheHourlyCap_RefusesEveryPhone_UntilTheOldestSmsLeavesTheWindow()
    {
        var world = WorldWith(perHour: 3, perDay: 50);
        for (var phone = 1; phone <= 3; phone++)
        {
            (await world.RequestCode(Number(phone))).Status.Should().Be(LoginCodeRequestStatus.Sent);
            world.Clock.Advance(TimeSpan.FromSeconds(10));
        }

        var refused = await world.RequestCode(Number(4));

        refused.Status.Should().Be(LoginCodeRequestStatus.HourlySmsLimitReached);
        refused.RetryAfterSeconds.Should().Be(3600 - 30);
        refused.MaskedPhone.Should().Be("(47) 9****-0000");
        world.Sender.Sent.Should().HaveCount(3, "o teto recusa antes de enviar");
        world.Challenges.Items.Should().HaveCount(3, "o pedido recusado não deixa desafio");

        world.Clock.Advance(TimeSpan.FromSeconds(3600 - 30));
        (await world.RequestCode(Number(4))).Status.Should().Be(LoginCodeRequestStatus.Sent);
    }

    [Fact]
    public async Task TheDailyCap_RefusesEveryPhone_UntilTheOldestSmsLeavesTheWindow()
    {
        var world = WorldWith(perHour: 3, perDay: 4);
        foreach (var hoursAgo in new[] { 5, 4, 3, 2 })
        {
            Sent(world, TimeSpan.FromHours(hoursAgo));
        }

        var refused = await world.RequestCode(Number(1));

        refused.Status.Should().Be(LoginCodeRequestStatus.DailySmsLimitReached);
        refused.RetryAfterSeconds.Should().Be(19 * 3600, "o mais antigo dos quatro sai da janela de 24 h em 19 h");
        world.Sender.Sent.Should().BeEmpty();

        world.Clock.Advance(TimeSpan.FromHours(19));
        (await world.RequestCode(Number(1))).Status.Should().Be(LoginCodeRequestStatus.Sent);
    }

    [Fact]
    public async Task WhenBothCapsAreReached_TheOneThatTakesLongerToOpenSetsTheStatusAndTheWait()
    {
        var dayBinds = WorldWith(perHour: 2, perDay: 3);
        Sent(dayBinds, TimeSpan.FromHours(2));
        Sent(dayBinds, TimeSpan.FromMinutes(50));
        Sent(dayBinds, TimeSpan.FromMinutes(20));

        var byDay = await dayBinds.RequestCode(Number(1));

        byDay.Status.Should().Be(LoginCodeRequestStatus.DailySmsLimitReached);
        byDay.RetryAfterSeconds.Should().Be(22 * 3600, "a vaga da hora abre em 10 min, mas a do dia só em 22 h");

        var hourBinds = WorldWith(perHour: 2, perDay: 3);
        Sent(hourBinds, TimeSpan.FromHours(23) + TimeSpan.FromMinutes(30));
        Sent(hourBinds, TimeSpan.FromMinutes(10));
        Sent(hourBinds, TimeSpan.FromMinutes(5));

        var byHour = await hourBinds.RequestCode(Number(1));

        byHour.Status.Should().Be(LoginCodeRequestStatus.HourlySmsLimitReached);
        byHour.RetryAfterSeconds.Should().Be(50 * 60, "a vaga do dia abre em 30 min, mas a da hora só em 50 min");
    }

    [Theory]
    [InlineData(1, 50, 3600, LoginCodeRequestStatus.Sent, 3600)]
    [InlineData(1, 50, 3599, LoginCodeRequestStatus.HourlySmsLimitReached, 3600)]
    [InlineData(1, 1, 86400, LoginCodeRequestStatus.Sent, 86400)]
    [InlineData(1, 1, 86399, LoginCodeRequestStatus.DailySmsLimitReached, 86400)]
    public async Task AnSmsExactlyOneWindowAgo_NoLongerCounts_AndOneSecondLessStillDoes(
        int perHour,
        int perDay,
        int secondsAgo,
        LoginCodeRequestStatus expected,
        int windowSeconds)
    {
        var world = WorldWith(perHour, perDay);
        Sent(world, TimeSpan.FromSeconds(secondsAgo));

        var request = await world.RequestCode(Number(1));

        request.Status.Should().Be(expected);
        if (expected != LoginCodeRequestStatus.Sent)
        {
            request.RetryAfterSeconds.Should().Be(windowSeconds - secondsAgo);
        }
    }

    [Fact]
    public async Task WithTheCapAlreadyReached_TheRefusalTakesNoLockAndSendsNothing()
    {
        var world = WorldWith(perHour: 1, perDay: 50);
        Sent(world, TimeSpan.FromMinutes(5));

        await world.RequestCode(Number(1));

        world.Challenges.CapacityCalls.Should().Equal(
            [nameof(InMemoryChallenges.NewestCreatedSince)],
            "quem já ia ser recusado não entra na fila de quem está enviando");
        world.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task UnderTheCap_TheRequestTakesTheLockAndCountsAgainWithIt()
    {
        var world = WorldWith(perHour: 5, perDay: 50);

        var request = await world.RequestCode(Number(1));

        request.Status.Should().Be(LoginCodeRequestStatus.Sent);
        world.Challenges.CapacityCalls.Should().Equal(
            nameof(InMemoryChallenges.NewestCreatedSince),
            nameof(InMemoryChallenges.TryLockSending),
            nameof(InMemoryChallenges.NewestCreatedSince));
        world.Challenges.LastSendingWait.Should().Be(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task TheWait_ComesFromTheSmsThatIsAtTheCap_NotFromTheOldestOne()
    {
        var world = WorldWith(perHour: 2, perDay: 20);
        for (var index = 0; index < 10; index++)
        {
            Sent(world, TimeSpan.FromMinutes(10 + index));
        }

        var request = await world.RequestCode(Number(1));

        request.Status.Should().Be(LoginCodeRequestStatus.HourlySmsLimitReached);
        request.RetryAfterSeconds.Should().Be(49 * 60, "abre vaga quando o segundo mais novo (11 min atrás) sai da hora: não o mais antigo");
    }

    [Fact]
    public async Task WhenTheLastSlotIsTakenWhileWaitingForTheLock_TheRequestIsRefusedAndSendsNothing()
    {
        var world = WorldWith(perHour: 1, perDay: 50);
        world.Challenges.WhileWaitingForTheLock = () => Sent(world, TimeSpan.Zero);

        var request = await world.RequestCode(Number(1));

        request.Status.Should().Be(LoginCodeRequestStatus.HourlySmsLimitReached);
        world.Sender.Sent.Should().BeEmpty();
        world.Challenges.Items.Should().ContainSingle("só o SMS do outro pedido, que usou a vaga");
        world.Challenges.CapacityCalls.Should().Equal(
            nameof(InMemoryChallenges.NewestCreatedSince),
            nameof(InMemoryChallenges.TryLockSending),
            nameof(InMemoryChallenges.NewestCreatedSince));
    }

    [Fact]
    public async Task WhenTheLockDoesNotComeInTime_TheRequestIsBusyAndNothingIsSent()
    {
        var world = WorldWith(perHour: 5, perDay: 50);
        world.Challenges.SendingLockFree = false;

        var request = await world.RequestCode(Number(1));

        request.Status.Should().Be(LoginCodeRequestStatus.SmsBusy);
        request.RetryAfterSeconds.Should().Be(5);
        world.Sender.Sent.Should().BeEmpty();
        world.Challenges.Items.Should().BeEmpty();
        world.Challenges.CapacityCalls.Should().Equal(
            nameof(InMemoryChallenges.NewestCreatedSince),
            nameof(InMemoryChallenges.TryLockSending));
    }

    [Fact]
    public async Task APhoneThatMustWait_IsToldSoBeforeTheCapIsConsulted()
    {
        var world = WorldWith(perHour: 1, perDay: 50);
        await world.RequestCode(Number(1));
        world.Challenges.CapacityCalls.Clear();
        world.Clock.Advance(TimeSpan.FromSeconds(20));

        var request = await world.RequestCode(Number(1));

        request.Status.Should().Be(LoginCodeRequestStatus.WaitToResend);
        world.Challenges.CapacityCalls.Should().BeEmpty("a recusa do celular vem antes e não mexe no teto");
    }

    [Fact]
    public async Task AnInvalidPhone_NeverTouchesTheCap()
    {
        var world = new IdentityWorld();

        var result = await world.RequestHandler().Handle(new RequestLoginCodeCommand("123"), default);

        result.IsFailure.Should().BeTrue();
        world.Challenges.CapacityCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task ASendThatFails_FailsTheRequest_AndLeavesTheCapToTheTransactionRollback()
    {
        var world = WorldWith(perHour: 5, perDay: 50);
        world.Sender.Outcome = Zelafy.SharedKernel.Results.Result.Failure(IdentityErrors.OtpSendFailed);

        var result = await world.RequestHandler().Handle(new RequestLoginCodeCommand(Number(1)), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.OtpSendFailed);
    }
}
