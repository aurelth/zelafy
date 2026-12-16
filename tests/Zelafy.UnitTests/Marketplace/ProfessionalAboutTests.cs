using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class ProfessionalAboutTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n \r\n\t ")]
    public void NothingWritten_IsTheEmptyText_NeverNull(string? input)
    {
        var result = ProfessionalAbout.Normalize(input);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public void TheText_IsKeptAsWritten_ExceptForTheEnds()
    {
        var result = ProfessionalAbout.Normalize("  8 anos de experiência em instalação e manutenção.  ");

        result.Value.Should().Be("8 anos de experiência em instalação e manutenção.");
    }

    [Fact]
    public void TheSpacesInTheMiddle_AreTheirs()
    {
        ProfessionalAbout.Normalize("Instalo   e limpo.").Value.Should().Be("Instalo   e limpo.");
    }

    [Fact]
    public void LineBreaks_AreKeptAsOneNewlineEach()
    {
        var result = ProfessionalAbout.Normalize("Primeira linha.\r\nSegunda linha.\rTerceira.\nQuarta.");

        result.Value.Should().Be("Primeira linha.\nSegunda linha.\nTerceira.\nQuarta.");
    }

    [Fact]
    public void TheAccents_AreStoredComposed_SoTheSameWordIsAlwaysTheSameText()
    {
        var decomposed = "Instalação"; // c + cedilha solta e a + til solto

        var result = ProfessionalAbout.Normalize(decomposed);

        result.Value.Should().Be("Instalação");
    }

    [Fact]
    public void ExactlyTheLimit_IsAccepted_AndOneMoreIsNot()
    {
        ProfessionalAbout.Normalize(new string('a', 300)).IsSuccess.Should().BeTrue();

        var over = ProfessionalAbout.Normalize(new string('a', 301));

        over.IsFailure.Should().BeTrue();
        over.Error.Should().Be(MarketplaceErrors.InvalidAbout);
    }

    [Fact]
    public void TheLimit_CountsTheTextAfterTheEndsAreTrimmed()
    {
        var text = "  " + new string('a', 300) + "  ";

        ProfessionalAbout.Normalize(text).Value.Should().HaveLength(300);
    }

    [Fact]
    public void TheLimit_CountsCharactersTheWayTheBrowserDoes()
    {
        // Um emoji vale 2 no "length" do navegador (par substituto), e é assim que o contador da tela o conta.
        ProfessionalAbout.Normalize(new string('a', 298) + "\U0001F600").IsSuccess.Should().BeTrue();
        ProfessionalAbout.Normalize(new string('a', 299) + "\U0001F600").IsFailure.Should().BeTrue();
    }

    [Theory]
    [InlineData("com\ttab")]
    [InlineData("com\0nulo")]
    [InlineData("com\u001bescape")]
    [InlineData("com\u0085nova linha")]
    public void ControlCharacters_AreRefused(string input)
    {
        var result = ProfessionalAbout.Normalize(input);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidAbout);
    }

    [Fact]
    public void HalfOfASurrogatePair_IsNotValidUnicodeAndIsRefused()
    {
        var result = ProfessionalAbout.Normalize("texto \ud83d solto");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidAbout);
    }
}
