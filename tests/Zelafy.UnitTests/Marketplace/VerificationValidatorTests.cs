using FluentValidation.Results;
using Zelafy.Marketplace.Application.Features.RemoveVerificationDocument;
using Zelafy.Marketplace.Application.Features.UploadVerificationDocument;
using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class VerificationValidatorTests
{
    private static ValidationResult ValidateUpload(string? type, Stream? content = null)
        => new UploadVerificationDocumentValidator()
            .Validate(new UploadVerificationDocumentCommand(Guid.NewGuid(), type, "foto.jpg", content!));

    private static ValidationResult ValidateRemove(string? type)
        => new RemoveVerificationDocumentValidator().Validate(new RemoveVerificationDocumentCommand(Guid.NewGuid(), type));

    [Theory]
    [InlineData("id-front")]
    [InlineData("id-back")]
    [InlineData("selfie")]
    [InlineData("proof-of-address")]
    public void EachDocumentOfTheList_Passes(string type)
    {
        ValidateUpload(type, Stream.Null).IsValid.Should().BeTrue();
        ValidateRemove(type).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("ID-FRONT")]
    [InlineData("id-front ")]
    [InlineData("passport")]
    [InlineData("../selfie")]
    public void ATypeOutsideTheList_IsRefused_WithTheErrorOfTheType(string? type)
    {
        foreach (var result in new[] { ValidateUpload(type, Stream.Null), ValidateRemove(type) })
        {
            var failure = result.Errors.Should().ContainSingle().Subject;
            failure.ErrorCode.Should().Be(MarketplaceErrors.InvalidDocumentType.Code);
            failure.ErrorMessage.Should().Be(MarketplaceErrors.InvalidDocumentType.Description);
        }
    }

    [Fact]
    public void WithoutAFileToRead_TheUploadIsRefused_AsAnInvalidFormat()
    {
        var failure = ValidateUpload("selfie", content: null).Errors.Should().ContainSingle().Subject;

        failure.ErrorCode.Should().Be(MarketplaceErrors.DocumentFormatInvalid.Code);
    }
}
