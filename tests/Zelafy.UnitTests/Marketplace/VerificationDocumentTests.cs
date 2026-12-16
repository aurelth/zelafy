using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class VerificationDocumentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static VerificationDocument ADocument(string? fileName = "documento-frente.jpg")
        => VerificationDocument.Create(UserId, "id-front", "verification/key-1", "image/jpeg", 2_100_000, fileName, Now);

    [Fact]
    public void ANewDocument_KeepsWhatWasSent()
    {
        var document = ADocument();

        document.UserId.Should().Be(UserId);
        document.Type.Should().Be("id-front");
        document.StorageKey.Should().Be("verification/key-1");
        document.ContentType.Should().Be("image/jpeg");
        document.SizeBytes.Should().Be(2_100_000);
        document.FileName.Should().Be("documento-frente.jpg");
        document.UploadedAt.Should().Be(Now);
    }

    [Fact]
    public void TheFileName_IsNormalized()
    {
        ADocument("C:\\fotos\\rg.jpg").FileName.Should().Be("rg.jpg");
        ADocument(null).FileName.Should().Be("foto");
    }

    [Fact]
    public void Replacing_SwapsTheFileAndKeepsThePersonAndTheType()
    {
        var document = ADocument();
        var later = Now.AddMinutes(5);

        document.Replace("verification/key-2", "image/png", 900_000, "nova.png", later);

        document.UserId.Should().Be(UserId);
        document.Type.Should().Be("id-front");
        document.StorageKey.Should().Be("verification/key-2");
        document.ContentType.Should().Be("image/png");
        document.SizeBytes.Should().Be(900_000);
        document.FileName.Should().Be("nova.png");
        document.UploadedAt.Should().Be(later);
    }

    [Fact]
    public void WithoutAPerson_TheDocumentIsNotCreated()
    {
        var create = () => VerificationDocument.Create(Guid.Empty, "id-front", "key", "image/jpeg", 10, "a.jpg", Now);

        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ATypeOutsideTheList_IsNotCreated()
    {
        var create = () => VerificationDocument.Create(UserId, "passport", "key", "image/jpeg", 10, "a.jpg", Now);

        create.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("", "image/jpeg", 10L)]
    [InlineData("key", "", 10L)]
    [InlineData("key", "image/jpeg", 0L)]
    [InlineData("key", "image/jpeg", -5L)]
    public void WithoutAKeyATypeOrASize_TheDocumentIsNotCreated(string key, string contentType, long size)
    {
        var create = () => VerificationDocument.Create(UserId, "id-front", key, contentType, size, "a.jpg", Now);

        create.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("", "image/jpeg", 10L)]
    [InlineData("key", "", 10L)]
    [InlineData("key", "image/jpeg", 0L)]
    public void ReplacingWithoutAKeyATypeOrASize_IsRefused(string key, string contentType, long size)
    {
        var document = ADocument();

        var replace = () => document.Replace(key, contentType, size, "a.jpg", Now);

        replace.Should().Throw<ArgumentException>();
        document.StorageKey.Should().Be("verification/key-1");
    }
}
