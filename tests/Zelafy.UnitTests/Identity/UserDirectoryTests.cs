using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Contracts;

namespace Zelafy.UnitTests.Identity;

public class UserDirectoryTests
{
    private static IUserDirectory Directory(IdentityWorld world) => new UserDirectory(world.Users);

    private static async Task<Guid> ASignedUpUser(IdentityWorld world, string phone, string name)
    {
        var session = await world.SignIn(phone);
        await world.CompleteProfile(session.UserId, name);
        return session.UserId;
    }

    [Fact]
    public async Task ACard_HasTheFullName_TheShortNameAndTheMaskedPhone()
    {
        var world = new IdentityWorld();
        var userId = await ASignedUpUser(world, IdentityWorld.Phone, "Carlos de Souza");

        var cards = await Directory(world).Find([userId], default);

        var card = cards.Should().ContainSingle().Subject.Value;
        card.UserId.Should().Be(userId);
        card.FullName.Should().Be("Carlos de Souza");
        card.ShortName.Should().Be("Carlos S.");
        card.MaskedPhone.Should().Be("(47) 9****-4567");
    }

    [Fact]
    public async Task ACard_SaysWhichPhotoThePersonHas_IfAny()
    {
        var world = new IdentityWorld();
        var userId = await ASignedUpUser(world, IdentityWorld.Phone, "Carlos de Souza");
        (await Directory(world).Find([userId], default))[userId].PhotoId.Should().BeNull();
        var photoId = Guid.NewGuid();
        world.Users.Items.Single().ChangePhoto(photoId);

        (await Directory(world).Find([userId], default))[userId].PhotoId.Should().Be(photoId);
    }

    [Fact]
    public async Task TheCard_NeverCarriesTheWholePhone()
    {
        var world = new IdentityWorld();
        var userId = await ASignedUpUser(world, IdentityWorld.Phone, "Carlos de Souza");

        var card = (await Directory(world).Find([userId], default))[userId];

        card.MaskedPhone.Should().NotContain("99123").And.NotContain(IdentityWorld.PhoneE164);
    }

    [Fact]
    public async Task SeveralPeople_AreFoundInOneRead()
    {
        var world = new IdentityWorld();
        var first = await ASignedUpUser(world, IdentityWorld.Phone, "Carlos Dias");
        var second = await ASignedUpUser(world, IdentityWorld.OtherPhone, "Ana Lima");
        var readsBefore = world.Users.ManyReads;

        var cards = await Directory(world).Find([first, second, first], default);

        cards.Keys.Should().BeEquivalentTo([first, second]);
        world.Users.ManyReads.Should().Be(readsBefore + 1, "uma ida ao repositório para todos, não uma por pessoa");
    }

    [Fact]
    public async Task APersonWhoDoesNotExist_IsLeftOut()
    {
        var world = new IdentityWorld();
        var userId = await ASignedUpUser(world, IdentityWorld.Phone, "Carlos Dias");

        var cards = await Directory(world).Find([userId, Guid.NewGuid()], default);

        cards.Keys.Should().Equal(userId);
    }

    [Fact]
    public async Task APersonWithoutTheProfileDone_HasNoCard()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var cards = await Directory(world).Find([session.UserId], default);

        cards.Should().BeEmpty("sem cadastro concluído a pessoa não tem nome");
    }

    [Fact]
    public async Task AskingForNobody_DoesNotTouchTheRepository()
    {
        var world = new IdentityWorld();

        var cards = await Directory(world).Find([], default);

        cards.Should().BeEmpty();
        world.Users.ManyReads.Should().Be(0);
    }
}
