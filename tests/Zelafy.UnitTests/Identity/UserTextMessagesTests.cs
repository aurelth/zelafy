using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserTextMessagesTests
{
    private const string Text = "Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.";

    private readonly IdentityWorld _world = new();
    private readonly RecordingTextSender _sender = new();

    private IUserTextMessages Messages() => new UserTextMessages(_world.Users, _sender);

    private async Task<Guid> ASignedUpUser()
    {
        var session = await _world.SignIn();
        await _world.CompleteProfile(session.UserId);
        return session.UserId;
    }

    [Fact]
    public async Task TheText_GoesToThePhoneOfThePerson_AsItIs()
    {
        var userId = await ASignedUpUser();

        var result = await Messages().Send(userId, Text, default);

        result.IsSuccess.Should().BeTrue();
        var sent = _sender.Sent.Should().ContainSingle().Subject;
        sent.Phone.E164.Should().Be(IdentityWorld.PhoneE164);
        sent.Text.Should().Be(Text);
    }

    [Fact]
    public async Task APersonWhoNoLongerExists_GetsNothing_AndTheCallerIsTold()
    {
        var result = await Messages().Send(Guid.NewGuid(), Text, default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.UserNotFound);
        _sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task WhenTheProviderRefuses_TheFailureIsPassedOn()
    {
        var userId = await ASignedUpUser();
        _sender.Outcome = Zelafy.SharedKernel.Results.Result.Failure(IdentityErrors.TextSendFailed);

        var result = await Messages().Send(userId, Text, default);

        result.Error.Should().Be(IdentityErrors.TextSendFailed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Zelafy: seu cadastro foi aprovado, parabéns.")]
    [InlineData("Zelafy:\nlinha nova")]
    [InlineData("Zelafy: 🙂")]
    public async Task AText_ThatIsEmptyOrNotPlainAscii_IsACallerError_AndNothingIsSent(string text)
    {
        var userId = await ASignedUpUser();

        var act = async () => await Messages().Send(userId, text, default);

        await act.Should().ThrowAsync<ArgumentException>();
        _sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task TheLimit_IsOneSmsSegment()
    {
        var userId = await ASignedUpUser();

        var atTheLimit = await Messages().Send(userId, new string('a', 160), default);
        var act = async () => await Messages().Send(userId, new string('a', 161), default);

        atTheLimit.IsSuccess.Should().BeTrue();
        await act.Should().ThrowAsync<ArgumentException>();
        _sender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task TheErrorOfABadText_DoesNotRepeatTheText()
    {
        var userId = await ASignedUpUser();

        var act = async () => await Messages().Send(userId, "Zelafy: João Pedro, aprovado", default);

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().NotContain("João");
    }
}
