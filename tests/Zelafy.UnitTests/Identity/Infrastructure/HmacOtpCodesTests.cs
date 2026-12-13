using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class HmacOtpCodesTests
{
    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;
    private static readonly PhoneNumber OtherPhone = PhoneNumber.Create(IdentityWorld.OtherPhone).Value;

    private static HmacOtpCodes Codes(int length = 6, string? key = null)
        => new(
            Options.Create(new OtpOptions { CodeLength = length }),
            Options.Create(new OtpInfrastructureOptions { HashKey = key ?? TestKeys.OtpHashKey }));

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void TheCode_HasExactlyTheConfiguredNumberOfDigits(int length)
    {
        var codes = Codes(length);

        var generated = Enumerable.Range(0, 500).Select(_ => codes.Generate()).ToList();

        generated.Should().OnlyContain(code => code.Length == length && code.All(char.IsAsciiDigit));
    }

    [Fact]
    public void TheCode_KeepsLeadingZeros()
    {
        var codes = Codes();

        // Cada código começa com zero em 1 de cada 10: em 2000 sorteios, não ter nenhum seria um defeito.
        Enumerable.Range(0, 2000).Select(_ => codes.Generate()).Should().Contain(code => code.StartsWith('0'));
    }

    [Fact]
    public void TheCodes_VaryAndUseAllTheDigitPositions()
    {
        var codes = Codes();

        var generated = Enumerable.Range(0, 1000).Select(_ => codes.Generate()).ToList();

        generated.Distinct().Count().Should().BeGreaterThan(900, "um sorteio de um milhão de possibilidades quase não repete em mil");
        for (var position = 0; position < 6; position++)
        {
            generated.Select(code => code[position]).Distinct().Count().Should().BeGreaterThan(5);
        }
    }

    [Fact]
    public void TheHash_IsTheSameForTheSamePhoneAndCode()
    {
        var codes = Codes();

        codes.Hash(Phone, "123456").Should().Be(codes.Hash(Phone, "123456"));
    }

    [Fact]
    public void TheHash_IsBoundToThePhone()
    {
        var codes = Codes();

        codes.Hash(Phone, "123456").Should().NotBe(codes.Hash(OtherPhone, "123456"));
    }

    [Fact]
    public void TheHash_IsBoundToTheCode()
    {
        var codes = Codes();

        codes.Hash(Phone, "123456").Should().NotBe(codes.Hash(Phone, "123457"));
    }

    [Fact]
    public void TheHash_IsBoundToTheSecretKey()
    {
        var hash = Codes().Hash(Phone, "123456");

        hash.Should().NotBe(Codes(key: TestKeys.AnotherOtpHashKey).Hash(Phone, "123456"));
    }

    [Fact]
    public void TheHash_IsLowercaseHexOfAnHmacSha256_AndRevealsNeitherCodeNorPhone()
    {
        var hash = Codes().Hash(Phone, "123456");

        hash.Should().MatchRegex("^[0-9a-f]{64}$");
        hash.Should().NotContain("123456");
        hash.Should().NotContain("5547991234567");
    }

    [Fact]
    public void AnUnkeyedHashOfTheCode_WouldNotMatch()
    {
        // O resumo sem chave (um SHA-256 puro) deixaria testar um milhão de códigos offline: aqui não confere.
        var plain = Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{Phone.E164}:123456")));

        Codes().Hash(Phone, "123456").Should().NotBe(plain);
    }

    [Fact]
    public void TheHash_RefusesNullArguments()
    {
        var codes = Codes();

        var withoutPhone = () => codes.Hash(null!, "123456");
        var withoutCode = () => codes.Hash(Phone, null!);

        withoutPhone.Should().Throw<ArgumentNullException>();
        withoutCode.Should().Throw<ArgumentNullException>();
    }
}
