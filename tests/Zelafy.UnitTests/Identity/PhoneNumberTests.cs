using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("(47) 99123-4567")]
    [InlineData("47991234567")]
    [InlineData("+55 47 99123-4567")]
    [InlineData("5547991234567")]
    [InlineData("  47 9 9123 4567  ")]
    public void AMobileNumber_IsNormalizedToE164(string input)
    {
        var result = PhoneNumber.Create(input);

        result.IsSuccess.Should().BeTrue();
        result.Value.E164.Should().Be("+5547991234567");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("4733123456")]
    [InlineData("479912345678")]
    [InlineData("04791234567")]
    [InlineData("40991234567")]
    [InlineData("47891234567")]
    [InlineData("+1 415 555 2671")]
    [InlineData("1234567890123")]
    public void ANumberThatIsNotABrazilianMobile_IsRefused(string? input)
    {
        var result = PhoneNumber.Create(input);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.InvalidPhone);
    }

    [Fact]
    public void TheNumber_IsShownWithoutItsMiddle()
    {
        PhoneNumber.Create("(47) 99123-4567").Value.Masked.Should().Be("(47) 9****-4567");
    }

    [Fact]
    public void TheSameNumberWrittenInTwoWays_IsTheSameNumber()
    {
        var first = PhoneNumber.Create("(47) 99123-4567").Value;
        var second = PhoneNumber.Create("+55 47 991234567").Value;

        first.Should().Be(second);
    }
}
