using Zelafy.SharedKernel.Security;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.SharedKernel.Security;

public class SecretKeysTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankKey_IsNotAKey(string? value)
    {
        SecretKeys.Decode(value).Should().BeNull();
    }

    [Fact]
    public void TextThatIsNotBase64_IsNotAKey()
    {
        SecretKeys.Decode("isto não é base64!!").Should().BeNull();
    }

    [Fact]
    public void AKeyShorterThanTheMinimum_IsRefused()
    {
        SecretKeys.Decode(TestKeys.Base64(1, SecretKeys.MinimumBytes - 1)).Should().BeNull();
    }

    [Theory]
    [InlineData(SecretKeys.MinimumBytes)]
    [InlineData(48)]
    [InlineData(64)]
    public void AKeyWithEnoughBytes_IsDecodedToTheSameBytes(int length)
    {
        var bytes = SecretKeys.Decode(TestKeys.Base64(7, length));

        bytes.Should().NotBeNull();
        bytes!.Should().HaveCount(length);
        bytes[0].Should().Be(7);
        bytes[^1].Should().Be(unchecked((byte)(7 + length - 1)));
    }

    [Fact]
    public void TheMinimumIs32Bytes_256Bits()
    {
        SecretKeys.MinimumBytes.Should().Be(32);
    }
}
