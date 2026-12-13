using Zelafy.Api.Http;

namespace Zelafy.UnitTests.Api.Http;

public class CorrelationIdTests
{
    public static TheoryData<string?> ValidIds => new()
    {
        "abc",
        "A-b_c.1",
        "0f8fad5b-d9cb-469f-a165-808c3a3d9f1e",
        new string('a', 64),
    };

    // Tudo o que permitiria forjar uma linha de log ou quebrar o JSON do log.
    public static TheoryData<string?> InvalidIds => new()
    {
        null,
        string.Empty,
        " ",
        "has space",
        "semi;colon",
        "new\nline",
        "carriage\rreturn",
        "tab\tchar",
        "ünicode",
        "{braces}",
        "quo\"te",
        "a,b",
        new string('a', 65),
    };

    [Theory]
    [MemberData(nameof(ValidIds))]
    public void IsValid_AcceptsSafeIds(string? candidate)
    {
        CorrelationId.IsValid(candidate).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(InvalidIds))]
    public void IsValid_RejectsAnythingThatCouldForgeALogLine(string? candidate)
    {
        CorrelationId.IsValid(candidate).Should().BeFalse();
    }

    [Fact]
    public void NewId_IsA32CharacterHexadecimalIdThatPassesTheValidation()
    {
        var id = CorrelationId.NewId();

        id.Should().MatchRegex("^[0-9a-f]{32}$");
        CorrelationId.IsValid(id).Should().BeTrue();
    }

    [Fact]
    public void NewId_IsDifferentEveryTime()
    {
        var ids = Enumerable.Range(0, 100).Select(_ => CorrelationId.NewId());

        ids.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void HeaderName_IsTheOneClientsAndProxiesSend()
    {
        CorrelationId.HeaderName.Should().Be("X-Correlation-Id");
    }
}
