using System.Text;
using Zelafy.Identity.Domain;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Identity;

public class ProfilePhotoImageTests
{
    private const string Secret = "GPS -26.9187,-49.0661";

    private static void ShouldBeRefused(byte[] file)
        => ProfilePhotoImage.Clean(file).Error.Should().Be(IdentityErrors.PhotoFormatInvalid);

    [Fact]
    public void APhotoWithNothingToRemove_ComesOutTheSame()
    {
        var file = JpegFile.Square();

        ProfilePhotoImage.Clean(file).Value.Should().Equal(file);
    }

    [Fact]
    public void WhereAndWithWhatThePhotoWasTaken_IsLeftOut_AndTheImageStaysTheSame()
    {
        var clean = ProfilePhotoImage.Clean(JpegFile.SquareWithMetadata(Secret)).Value;

        Encoding.Latin1.GetString(clean).Should().NotContain("GPS").And.NotContain("Exif").And.NotContain("JFIF");
        clean.Should().Equal(JpegFile.Square(), "o que sobra é exatamente a imagem");
    }

    [Theory]
    [InlineData(0xE0)]
    [InlineData(0xE1)]
    [InlineData(0xE2)]
    [InlineData(0xEE)]
    [InlineData(0xEF)]
    [InlineData(0xFE)]
    public void EveryBlockThatIsNotTheImage_IsLeftOut(byte marker)
    {
        var file = new JpegFile().Segment(marker, 1, 2, 3).Tables().Frame(512, 512).Scan().End();

        ProfilePhotoImage.Clean(file).Value.Should().Equal(JpegFile.Square());
    }

    [Fact]
    public void WhatComesAfterTheEndOfTheImage_IsLeftOut()
    {
        byte[] file = [.. JpegFile.Square(), .. Encoding.ASCII.GetBytes(Secret), .. JpegFile.Square()];

        ProfilePhotoImage.Clean(file).Value.Should().Equal(JpegFile.Square());
    }

    [Fact]
    public void AProgressivePhoto_WithManyScansAndABlockHiddenBetweenThem_KeepsTheScansAndLosesTheBlock()
    {
        JpegFile Start() => new JpegFile().Tables().Frame(512, 512, marker: 0xC2).Scan();
        var file = Start().Segment(0xE1, Encoding.ASCII.GetBytes(Secret)).Segment(0xC4, 1, 2).Scan().End();
        var expected = Start().Segment(0xC4, 1, 2).Scan().End();

        ProfilePhotoImage.Clean(file).Value.Should().Equal(expected);
    }

    [Fact]
    public void TheFillBytesTheFormatAllowsBeforeAMark_AreAccepted_AndNotKept()
    {
        var file = new JpegFile().Raw(0xFF, 0xFF).Tables().Frame(512, 512).Scan().End();

        ProfilePhotoImage.Clean(file).Value.Should().Equal(JpegFile.Square());
    }

    [Theory]
    [InlineData(0xC0)]
    [InlineData(0xC1)]
    [InlineData(0xC2)]
    public void TheKindsOfJpegTheBrowsersShow_AreAccepted(byte frame)
    {
        ProfilePhotoImage.Clean(new JpegFile().Tables().Frame(512, 512, frame).Segment(0xDD, 0, 4).Scan().End()).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0xC3)]
    [InlineData(0xC5)]
    [InlineData(0xC9)]
    [InlineData(0xDC)]
    [InlineData(0x01)]
    [InlineData(0xDF)]
    [InlineData(0xF0)]
    public void AnyOtherBlock_IsRefused(byte marker)
    {
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512).Segment(marker, 1, 2).Scan().End());
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512, marker).Scan().End());
    }

    [Theory]
    [InlineData(128)]
    [InlineData(512)]
    [InlineData(1024)]
    public void ASquareOfTheRightSize_IsAccepted(int side)
        => ProfilePhotoImage.Clean(JpegFile.Square(side)).IsSuccess.Should().BeTrue();

    [Theory]
    [InlineData(127, 127)]
    [InlineData(1025, 1025)]
    [InlineData(512, 511)]
    [InlineData(511, 512)]
    [InlineData(0, 0)]
    public void ASizeThatIsNotTheOneOfAProfilePhoto_IsRefused(int width, int height)
        => ShouldBeRefused(new JpegFile().Tables().Frame(width, height).Scan().End());

    [Fact]
    public void AGrayPhoto_IsAccepted_ButNotOtherNumbersOfColorsNorMoreBitsPerColor()
    {
        ProfilePhotoImage.Clean(new JpegFile().Tables().Frame(512, 512, components: 1).Scan().End()).IsSuccess.Should().BeTrue();
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512, components: 4).Scan().End());
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512, components: 2).Scan().End());
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512, precision: 12).Scan().End());
    }

    [Fact]
    public void AFrameWithoutRoomForItsOwnSize_IsRefused()
        => ShouldBeRefused(new JpegFile().Tables().Segment(0xC0, 8, 2, 0, 2, 0).Scan().End());

    [Fact]
    public void TwoFrames_OrAnImageBeforeItsFrame_OrNoImageAtAll_AreRefused()
    {
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512).Frame(512, 512).Scan().End());
        ShouldBeRefused(new JpegFile().Tables().Scan().Frame(512, 512).Scan().End());
        ShouldBeRefused(new JpegFile().Tables().Frame(512, 512).End());
    }

    [Fact]
    public void APhotoCutAtAnyPoint_IsRefused_AndNeverBreaksTheReading()
    {
        var file = JpegFile.SquareWithMetadata(Secret);

        for (var length = 0; length < file.Length; length++)
        {
            ShouldBeRefused(file[..length]);
        }
    }

    [Fact]
    public void ABlockThatSaysItIsShorterThanItsOwnSize_IsRefused()
        => ShouldBeRefused(new JpegFile().Raw(0xFF, 0xDB, 0, 1).Tables().Frame(512, 512).Scan().End());

    [Fact]
    public void SomethingThatIsNotAMarkBetweenTheBlocks_IsRefused()
        => ShouldBeRefused(new JpegFile().Raw(0x00).Tables().Frame(512, 512).Scan().End());

    [Fact]
    public void WhatIsNotAJpeg_IsRefused()
    {
        ShouldBeRefused([]);
        ShouldBeRefused(Photos.Png(2048));
        ShouldBeRefused(Encoding.ASCII.GetBytes("<svg onload=alert(1)>"));
        ShouldBeRefused(Photos.Jpeg(2048));
    }
}
