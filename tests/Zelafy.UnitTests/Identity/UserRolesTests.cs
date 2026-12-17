using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserRolesTests
{
    [Theory]
    [InlineData(UserRole.Client, "client")]
    [InlineData(UserRole.Professional, "professional")]
    public void EachRoleOfTheSignUp_HasAStableLowercaseCode_ThatParsesBack(UserRole role, string code)
    {
        role.Code().Should().Be(code);

        UserRoles.TryParse(code, out var parsed).Should().BeTrue();
        parsed.Should().Be(role);
    }

    [Fact]
    public void TheAdmin_HasACode_ButNobodyChoosesItAtSignUp()
    {
        UserRole.Admin.Code().Should().Be("admin");

        UserRoles.TryParse("admin", out var role).Should().BeFalse("o Admin é dado por quem administra, nunca escolhido no cadastro");
        role.Should().Be(default(UserRole));
    }

    [Fact]
    public void TheAdminCode_IsTheOneTheApiChecksInTheToken()
    {
        UserRoles.AdminCode.Should().Be(Zelafy.SharedKernel.Security.AccessTokenRoles.Admin);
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
    [InlineData(4)]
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
        UserRoles.AdminCode.Should().Be("admin");
    }
}
