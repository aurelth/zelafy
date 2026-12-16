using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class ReviewNotesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\r\n")]
    public void TheReason_IsRequired(string? input)
    {
        var result = ReviewNotes.Normalize(input);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidReviewNote);
    }

    [Fact]
    public void TheReason_IsStoredNormalized()
    {
        var result = ReviewNotes.Normalize("  A foto da frente ficou desfocada.\r\nEnvie outra.  ");

        result.Value.Should().Be("A foto da frente ficou desfocada.\nEnvie outra.");
    }

    [Fact]
    public void ExactlyTheLimit_IsAccepted_AndOneMoreIsNot()
    {
        ReviewNotes.Normalize(new string('a', 300)).IsSuccess.Should().BeTrue();

        var over = ReviewNotes.Normalize(new string('a', 301));

        over.IsFailure.Should().BeTrue();
        over.Error.Should().Be(MarketplaceErrors.InvalidReviewNote);
    }

    [Fact]
    public void ControlCharacters_AreRefused_ButTheLineBreakIsNot()
    {
        ReviewNotes.Normalize("Linha 1\nLinha 2").IsSuccess.Should().BeTrue();
        ReviewNotes.Normalize("Com\u0007sino").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void InvalidUnicode_IsRefused()
    {
        ReviewNotes.Normalize("Quebrado\uD800").IsFailure.Should().BeTrue();
    }
}
