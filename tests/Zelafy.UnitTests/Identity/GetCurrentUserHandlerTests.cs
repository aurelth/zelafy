using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Identity;

public class GetCurrentUserHandlerTests
{
    private readonly InMemoryUsers _users = new();

    private GetCurrentUserHandler Handler() => new(_users);

    [Fact]
    public async Task AnExistingUser_IsReturnedWithTheMaskedPhone()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, IdentityWorld.Start);
        _users.Items.Add(user);

        var result = await Handler().Handle(new GetCurrentUserQuery(user.Id), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(user.Id);
        result.Value.MaskedPhone.Should().Be(user.Phone.Masked);
        result.Value.CreatedAt.Should().Be(IdentityWorld.Start);
    }

    [Fact]
    public async Task TheFullNumber_NeverLeavesTheHandler()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, IdentityWorld.Start);
        _users.Items.Add(user);

        var result = await Handler().Handle(new GetCurrentUserQuery(user.Id), default);

        result.Value.MaskedPhone.Should().NotContain("99123-4567").And.NotContain(IdentityWorld.PhoneE164);
    }

    [Fact]
    public async Task AUserThatDoesNotExistAnymore_IsAnInvalidSession()
    {
        var result = await Handler().Handle(new GetCurrentUserQuery(Guid.NewGuid()), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.SessionInvalid);
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task OnlyTheAskedUser_IsReturned()
    {
        var first = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, IdentityWorld.Start);
        var second = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.OtherPhone).Value, IdentityWorld.Start);
        _users.Items.AddRange([first, second]);

        var result = await Handler().Handle(new GetCurrentUserQuery(second.Id), default);

        result.Value.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task AUserWithoutAProfile_HasNoNameNorRoles()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, IdentityWorld.Start);
        _users.Items.Add(user);

        var current = (await Handler().Handle(new GetCurrentUserQuery(user.Id), default)).Value;

        current.Name.Should().BeNull();
        current.Roles.Should().BeEmpty();
        current.ProfileComplete.Should().BeFalse();
    }

    [Fact]
    public async Task AUserWithAProfile_ShowsTheNameTheRoleCodesAndTheCompletion()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, IdentityWorld.Start);
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Professional, "v1", IdentityWorld.Start);
        _users.Items.Add(user);

        var current = (await Handler().Handle(new GetCurrentUserQuery(user.Id), default)).Value;

        current.Name.Should().Be("Maria Souza");
        current.Roles.Should().Equal("professional");
        current.ProfileComplete.Should().BeTrue();
    }

    [Fact]
    public async Task TheProfileData_NeverBringsTheFullPhone()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, IdentityWorld.Start);
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "v1", IdentityWorld.Start);
        _users.Items.Add(user);

        var current = (await Handler().Handle(new GetCurrentUserQuery(user.Id), default)).Value;

        System.Text.Json.JsonSerializer.Serialize(current).Should().NotContain("99123-4567").And.NotContain(IdentityWorld.PhoneE164);
    }
}
