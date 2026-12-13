using Zelafy.Identity.Infrastructure.Security;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class RandomRefreshTokensTests
{
    private readonly RandomRefreshTokens _tokens = new();

    [Fact]
    public void ANewToken_Has256BitsInUrlSafeText()
    {
        var issued = _tokens.New();

        // 32 bytes em base64url sem preenchimento: 43 caracteres.
        issued.Value.Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
    }

    [Fact]
    public void TheTokens_NeverRepeat()
    {
        var issued = Enumerable.Range(0, 2000).Select(_ => _tokens.New().Value).ToList();

        issued.Distinct().Should().HaveCount(issued.Count);
    }

    [Fact]
    public void TheStoredHash_IsTheHashOfTheToken()
    {
        var issued = _tokens.New();

        issued.Hash.Should().Be(_tokens.Hash(issued.Value));
    }

    [Fact]
    public void TheHash_IsSha256InLowercaseHex_AndDoesNotContainTheToken()
    {
        var issued = _tokens.New();

        issued.Hash.Should().MatchRegex("^[0-9a-f]{64}$");
        issued.Hash.Should().NotContain(issued.Value);
    }

    [Fact]
    public void TheHash_IsStableAndDiffersBetweenTokens()
    {
        _tokens.Hash("um").Should().Be(_tokens.Hash("um"));
        _tokens.Hash("um").Should().NotBe(_tokens.Hash("dois"));
        _tokens.Hash("abc").Should().Be("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
    }

    [Fact]
    public void TheHash_RefusesANullToken()
    {
        var act = () => _tokens.Hash(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
