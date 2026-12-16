using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class DocumentRulesTests
{
    [Fact]
    public void TheDocuments_AreTheFourOfTheScreen_WithStableCodesInTheScreenOrder()
    {
        // Estes códigos são o contrato com o front-end e com o que já está gravado: mudar um exige migrar os dados.
        DocumentTypes.All.Should().Equal("id-front", "id-back", "selfie", "proof-of-address");
    }

    [Theory]
    [InlineData("id-front")]
    [InlineData("id-back")]
    [InlineData("selfie")]
    [InlineData("proof-of-address")]
    public void ACodeOfTheList_IsAccepted(string code)
    {
        var result = DocumentTypes.Parse(code);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("ID-FRONT")]
    [InlineData(" selfie")]
    [InlineData("selfie ")]
    [InlineData("passport")]
    [InlineData("id_front")]
    public void AnythingElse_IsRefused_WithoutVariationOfCaseOrSpaces(string? code)
    {
        var result = DocumentTypes.Parse(code);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidDocumentType);
    }

    [Fact]
    public void TheLimit_IsTenMegabytes()
    {
        DocumentImage.MaxBytes.Should().Be(10 * 1024 * 1024);
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(2_000_000L)]
    [InlineData(10L * 1024 * 1024)]
    public void ASizeFromOneByteUpToTheLimit_IsAccepted(long length)
    {
        DocumentImage.CheckSize(length).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void AnEmptyFile_IsNotAPhoto(long length)
    {
        var result = DocumentImage.CheckSize(length);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.DocumentFormatInvalid);
    }

    [Fact]
    public void OneByteOverTheLimit_IsTooLarge()
    {
        var result = DocumentImage.CheckSize((10L * 1024 * 1024) + 1);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.DocumentTooLarge);
    }

    [Fact]
    public void AJpeg_IsRecognizedByItsFirstBytes()
    {
        var result = DocumentImage.ContentTypeOf([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46]);

        result.Value.Should().Be("image/jpeg");
    }

    [Fact]
    public void AJpegWithExifOrAnyOtherMarker_IsStillAJpeg()
    {
        DocumentImage.ContentTypeOf([0xFF, 0xD8, 0xFF, 0xE1, 0x12, 0x34, 0x45, 0x78]).Value.Should().Be("image/jpeg");
        DocumentImage.ContentTypeOf([0xFF, 0xD8, 0xFF]).Value.Should().Be("image/jpeg");
    }

    [Fact]
    public void APng_IsRecognizedByItsFirstBytes()
    {
        var result = DocumentImage.ContentTypeOf([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        result.Value.Should().Be("image/png");
    }

    [Theory]
    [InlineData("47494638396101000100")] // GIF
    [InlineData("524946462400000057454250")] // WebP
    [InlineData("255044462D312E34")] // PDF
    [InlineData("3C3F786D6C20")] // texto: <?xml
    [InlineData("0000001866747970")] // HEIC e MP4 (ftyp)
    [InlineData("FFD8")] // JPEG incompleto
    [InlineData("89504E470D0A1A")] // PNG incompleto, falta um byte
    [InlineData("89504E470D0A1A0B")] // PNG com o último byte errado
    [InlineData("")]
    public void AnythingThatIsNotAJpegOrPng_IsRefused_WhateverTheNameSays(string hex)
    {
        var header = Convert.FromHexString(hex);

        var result = DocumentImage.ContentTypeOf(header);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.DocumentFormatInvalid);
    }

    [Fact]
    public void TheHeaderLength_CoversTheLongestSignature()
    {
        DocumentImage.HeaderLength.Should().Be(8);
    }

    [Theory]
    [InlineData("documento-frente.jpg", "documento-frente.jpg")]
    [InlineData("  rg frente.PNG  ", "rg frente.PNG")]
    [InlineData("C:\\Users\\Maria\\Fotos\\cnh.jpg", "cnh.jpg")]
    [InlineData("/home/maria/fotos/cnh.jpg", "cnh.jpg")]
    [InlineData("..\\..\\etc\\passwd", "passwd")]
    [InlineData("foto\u0000.jpg", "foto.jpg")]
    [InlineData("a\r\nb.jpg", "ab.jpg")]
    public void TheFileName_IsOnlyTheNameWithoutFolderOrControlCharacters(string input, string expected)
    {
        DocumentFileName.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/pasta/")]
    [InlineData("\u0001\u0002")]
    public void WithoutAName_TheLabelIsTheFallback(string? input)
    {
        DocumentFileName.Normalize(input).Should().Be("foto");
    }

    [Fact]
    public void ALongName_IsCutAtOneHundredCharacters()
    {
        var name = DocumentFileName.Normalize(new string('a', 150) + ".jpg");

        name.Should().HaveLength(100);
        name.Should().Be(new string('a', 100));
    }

    [Fact]
    public void TheAccents_AreStoredComposed()
    {
        DocumentFileName.Normalize("comprovante-residência.jpg").Should().Be("comprovante-residência.jpg");
    }

    [Fact]
    public void AnInvalidUnicodeName_FallsBack()
    {
        DocumentFileName.Normalize("foto\uD800.jpg").Should().Be("foto");
    }
}
