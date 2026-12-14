using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserRolesTests
{
    [Theory]
    [InlineData(UserRole.Client, "client")]
    [InlineData(UserRole.Professional, "professional")]
    public void EachRole_HasAStableLowercaseCode_ThatParsesBack(UserRole role, string code)
    {
        role.Code().Should().Be(code);

        UserRoles.TryParse(code, out var parsed).Should().BeTrue();
        parsed.Should().Be(role);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Client")]
    [InlineData("PROFESSIONAL")]
    [InlineData(" client")]
    [InlineData("client ")]
    [InlineData("admin")]
    [InlineData("cliente")]
    public void AnythingButTheTwoExactCodes_IsRefused(string? code)
    {
        UserRoles.TryParse(code, out var role).Should().BeFalse();
        role.Should().Be(default(UserRole));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void ARoleThatDoesNotExist_HasNoCode(int value)
    {
        var act = () => ((UserRole)value).Code();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void TheCodesInTheConstants_AreTheOnesInUse()
    {
        UserRoles.ClientCode.Should().Be("client");
        UserRoles.ProfessionalCode.Should().Be("professional");
    }
}
