using System.Net;
using Zelafy.IntegrationTests.Identity;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>A API com o envio de fotos limitado a 3 pedidos por endereço (o balde volta por inteiro em uma hora).</summary>
public sealed class DocumentUploadRateLimitFixture : IdentityApiFixture
{
    protected override IReadOnlyDictionary<string, string?>? Settings { get; } = new Dictionary<string, string?>
    {
        ["RateLimiting:DocumentUpload:PermitLimit"] = "3",
        ["RateLimiting:DocumentUpload:Window"] = "01:00:00",
    };
}

public class DocumentUploadRateLimitTests(DocumentUploadRateLimitFixture fixture) : IClassFixture<DocumentUploadRateLimitFixture>
{
    [Fact]
    public async Task OnlyTheUploadOfPhotosIsLimited_AndTheExcessAnswers429WithTheTimeToWait()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            new { services = new[] { "cleaning-home" }, cities = new[] { "blumenau" }, about = "" });

        for (var i = 0; i < 3; i++)
        {
            (await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg())).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var refused = await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg());
        var body = await Json(refused);

        refused.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        Code(body).Should().Be("http.rate_limited");
        refused.Headers.RetryAfter.Should().NotBeNull();
        body.GetProperty("retryAfterSeconds").GetInt32().Should().BeGreaterThan(0);

        // Tirar a foto, ver o perfil e mandar para análise continuam livres: o limite é do que carrega até 10 MB.
        (await person.Client.RemoveDocument(person.AccessToken, "id-front")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await person.Client.GetProfessionalProfile(person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await person.Client.SubmitVerification(person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
