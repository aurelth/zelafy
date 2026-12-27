using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.IntegrationTests.Admin;
using Zelafy.IntegrationTests.Identity;
using Zelafy.IntegrationTests.Storage;
using Zelafy.SharedKernel.Storage;
using Zelafy.Storage;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>A API guardando as fotos dos documentos no S3 (um S3 de mentira, que confere a assinatura de cada pedido).</summary>
public sealed class S3ApiFixture : IdentityApiFixture
{
    internal FakeS3Server S3 { get; } = FakeS3Server.Start();

    protected override IReadOnlyDictionary<string, string?>? Settings => new Dictionary<string, string?>
    {
        ["Marketplace:Documents:Storage"] = "S3",
        ["Marketplace:Documents:S3:BucketName"] = FakeS3Server.BucketName,
        ["Marketplace:Documents:S3:Region"] = FakeS3Server.Region,
        ["Marketplace:Documents:S3:AccessKeyId"] = FakeS3Server.AccessKeyId,
        ["Marketplace:Documents:S3:SecretAccessKey"] = FakeS3Server.SecretAccessKey,
        ["Marketplace:Documents:S3:ServiceUrl"] = S3.Url,
    };

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await S3.DisposeAsync();
    }
}

/// <summary>
/// O caminho inteiro de uma foto com o S3 no lugar da memória: a pessoa envia, o objeto aparece no bucket com a chave
/// do módulo, o Admin lê os mesmos bytes, a troca apaga o objeto antigo e a retirada apaga o novo.
/// </summary>
public class S3VerificationFlowTests(S3ApiFixture fixture) : IClassFixture<S3ApiFixture>
{
    private IdentityApiFactory Factory => fixture.Factory;

    private FakeS3Server S3 => fixture.S3;

    private static string KeyPrefix(Guid userId) => $"verification/{userId:N}/";

    private async Task<SignedIn> AProfessional()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        (await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            new { services = new[] { "cleaning-home" }, cities = new[] { "blumenau" }, about = "" })).StatusCode.Should().Be(HttpStatusCode.OK);
        return person;
    }

    [Fact]
    public void TheApiUsesTheS3Storage_NotTheMemoryOne()
    {
        Factory.Services.GetRequiredService<IFileStorage>().Should().BeOfType<S3FileStorage>();
    }

    [Fact]
    public async Task AnUploadedPhoto_LandsInTheBucketUnderTheModuleKey_AndTheAdminReadsTheSameBytes()
    {
        var bytes = Photos.Png(4096);
        var person = await MarketplaceSignIn.SignIn(Factory);
        await AdminTestKit.SendForReview(person.Client, person.AccessToken, idFront: bytes);
        var admin = await MarketplaceSignIn.SignIn(Factory);
        var adminToken = await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId);

        var stored = S3.Keys().Where(key => key.StartsWith(KeyPrefix(person.UserId), StringComparison.Ordinal)).ToList();
        var photo = await admin.Client.Get($"/api/admin/verifications/{person.UserId}/documents/id-front", adminToken);

        stored.Should().HaveCount(4);
        stored.Should().OnlyContain(key => key.Contains("/id-front/") || key.Contains("/id-back/") || key.Contains("/selfie/") || key.Contains("/proof-of-address/"));
        photo.StatusCode.Should().Be(HttpStatusCode.OK);
        photo.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await photo.Content.ReadAsByteArrayAsync()).Should().Equal(bytes);
    }

    [Fact]
    public async Task ReplacingAPhoto_RemovesTheOldObject_AndRemovingItRemovesTheNewOne()
    {
        var person = await AProfessional();
        var prefix = KeyPrefix(person.UserId);

        (await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg(100))).StatusCode.Should().Be(HttpStatusCode.OK);
        var first = S3.Keys().Single(key => key.StartsWith(prefix, StringComparison.Ordinal));

        (await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg(200))).StatusCode.Should().Be(HttpStatusCode.OK);
        var second = S3.Keys().Single(key => key.StartsWith(prefix, StringComparison.Ordinal));

        second.Should().NotBe(first, "cada envio ganha uma chave nova, e a antiga é apagada");
        S3.Find(second)!.Content.Should().HaveCount(200);

        (await person.Client.RemoveDocument(person.AccessToken, "selfie")).StatusCode.Should().Be(HttpStatusCode.OK);
        S3.Keys().Should().NotContain(key => key.StartsWith(prefix, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheProfilePhoto_LandsInItsOwnFolderOfTheSameBucket_AndIsReplacedAndRemovedThere()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        var prefix = $"profile-photos/{person.UserId:N}/";
        List<string> Keys() => [.. S3.Keys().Where(key => key.StartsWith(prefix, StringComparison.Ordinal))];

        (await person.Client.UploadPhoto(person.AccessToken, JpegFile.SquareWithMetadata("GPS"))).StatusCode.Should().Be(HttpStatusCode.OK);
        var first = Keys().Should().ContainSingle().Subject;
        S3.Find(first)!.Content.Should().Equal(JpegFile.Square());
        (await (await person.Client.Get("/api/profile/photo", person.AccessToken)).Content.ReadAsByteArrayAsync()).Should().Equal(JpegFile.Square());

        (await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square(256))).StatusCode.Should().Be(HttpStatusCode.OK);
        Keys().Should().ContainSingle().Which.Should().NotBe(first);

        (await person.Client.Delete("/api/profile/photo", person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        Keys().Should().BeEmpty();
    }

    [Fact]
    public async Task IfTheBucketIsDown_TheUploadFailsCleanly_AndNothingIsRecorded()
    {
        var person = await AProfessional();
        S3.FailNext(500, "InternalError", times: 1 + S3ClientFactory.MaxRetries);

        var response = await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg());
        var after = await person.Client.GetProfessionalProfile(person.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        S3.PendingFaults.Should().Be(0, "o SDK tentou todas as vezes que devia, e nenhum erro sobrou para o teste seguinte");
        S3.Keys().Should().NotContain(key => key.StartsWith(KeyPrefix(person.UserId), StringComparison.Ordinal));
        (await after.Content.ReadAsStringAsync()).Should().NotContain("selfie\":{", "a foto que não chegou ao bucket não pode constar como enviada");
    }
}
