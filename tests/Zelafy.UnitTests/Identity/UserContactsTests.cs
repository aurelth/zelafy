using Zelafy.Identity.Application;

namespace Zelafy.UnitTests.Identity;

public class UserContactsTests
{
    [Fact]
    public async Task ThePhone_ComesWhole_AndNobodyHasNone()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        var contacts = new UserContacts(world.Users);

        (await contacts.FindPhone(session.UserId, default)).Should().Be(world.Users.Items.Single().Phone.E164).And.StartWith("+55");
        (await contacts.FindPhone(Guid.NewGuid(), default)).Should().BeNull();
    }
}
