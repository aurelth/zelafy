using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelafy.Api.Http;
using Zelafy.IntegrationTests.Admin;
using Zelafy.IntegrationTests.Marketplace;
using Zelafy.Storage;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// A foto de perfil de ponta a ponta pela API, sobre um PostgreSQL de verdade: pôr, trocar, ver e tirar a própria, a
/// equipe vendo e tirando a de alguém, o que nunca é guardado (o lugar em que a foto foi tirada) e quem não pode.
/// </summary>
public class ProfilePhotoFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string Mine = "/api/profile/photo";

    private const string Secret = "GPS -26.9187,-49.0661";

    private IdentityApiFactory Factory => fixture.Factory;

    private InMemoryFileStorage Storage => Factory.Services.GetRequiredService<InMemoryFileStorage>();

    private static string Of(Guid userId) => $"/api/admin/people/{userId}/photo";

    private IReadOnlyList<string> FilesOf(Guid userId) => Storage.KeysOf(userId, "profile-photos");

    private async Task<(Guid? PhotoId, bool RemovedByTeam)> Stored(Guid userId)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand("SELECT photo_id, photo_removed_by_team FROM identity.users WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue();
        return (reader.IsDBNull(0) ? null : reader.GetGuid(0), reader.GetBoolean(1));
    }

    private Task<long> Discarded(Guid userId) => fixture.Database.Scalar<long>(
        "SELECT count(*) FROM identity.discarded_photos WHERE storage_key LIKE @prefix",
        new NpgsqlParameter("prefix", $"%{userId:N}%"));

    private async Task<(SignedIn Admin, string Token)> AnAdmin()
    {
        var admin = await MarketplaceSignIn.SignIn(Factory);
        return (admin, await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId));
    }

    private static Guid? PhotoIdIn(JsonElement user)
        => user.GetProperty("photoId").ValueKind == JsonValueKind.Null ? null : user.GetProperty("photoId").GetGuid();

    [Fact]
    public async Task ThePhoto_IsStoredWithoutWhereItWasTaken_AndComesBackOnTheNextRequests()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);

        var response = await person.Client.UploadPhoto(person.AccessToken, JpegFile.SquareWithMetadata(Secret));
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var photoId = PhotoIdIn(body);
        photoId.Should().NotBeNull();
        body.GetProperty("name").GetString().Should().Be("Maria Souza");
        body.GetProperty("photoRemovedByTeam").GetBoolean().Should().BeFalse();
        (await Stored(person.UserId)).Should().Be((photoId, false));
        PhotoIdIn(await Json(await person.Client.Me(person.AccessToken))).Should().Be(photoId);

        var key = FilesOf(person.UserId).Should().ContainSingle().Subject;
        Storage.Read(key).Should().Equal(JpegFile.Square());

        var shown = await person.Client.Get(Mine, person.AccessToken);
        shown.StatusCode.Should().Be(HttpStatusCode.OK);
        shown.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        shown.Headers.CacheControl!.NoStore.Should().BeTrue();
        shown.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        var bytes = await shown.Content.ReadAsByteArrayAsync();
        bytes.Should().Equal(JpegFile.Square());
        Encoding.Latin1.GetString(bytes).Should().NotContain("GPS");
    }

    [Fact]
    public async Task AnotherPhoto_ReplacesTheFirst_AndTheOldFileIsErased()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        var first = PhotoIdIn(await Json(await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square())));

        var second = PhotoIdIn(await Json(await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square(256))));

        second.Should().NotBeNull();
        (second == first).Should().BeFalse("cada foto ganha um id novo");
        FilesOf(person.UserId).Should().Equal($"profile-photos/{person.UserId:N}/{second:N}");
        (await Discarded(person.UserId)).Should().Be(0);
        (await (await person.Client.Get(Mine, person.AccessToken)).Content.ReadAsByteArrayAsync()).Should().Equal(JpegFile.Square(256));
    }

    [Fact]
    public async Task RemovingThePhoto_ErasesTheFile_AndCanBeRepeated()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square());

        var removed = await person.Client.Delete(Mine, person.AccessToken);
        var again = await person.Client.Delete(Mine, person.AccessToken);

        removed.StatusCode.Should().Be(HttpStatusCode.OK);
        again.StatusCode.Should().Be(HttpStatusCode.OK);
        PhotoIdIn(await Json(removed)).Should().BeNull();
        (await Stored(person.UserId)).Should().Be((null, false));
        FilesOf(person.UserId).Should().BeEmpty();
        var gone = await person.Client.Get(Mine, person.AccessToken);
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Code(await Json(gone)).Should().Be("identity.photo.unavailable");
    }

    [Fact]
    public async Task ThePhoto_DoesNotTouchTheNameTheRolesOrTheAcceptance_AndTheOthersDoNotTouchThePhoto()
    {
        var person = await MarketplaceSignIn.SignIn(Factory, "professional");
        var photoId = PhotoIdIn(await Json(await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square())));

        var renamed = await Json(await person.Client.UpdateProfile(person.AccessToken, new { name = "Maria Lima" }));
        await person.Client.Refresh();

        PhotoIdIn(renamed).Should().Be(photoId);
        var me = await Json(await person.Client.Me(person.AccessToken));
        PhotoIdIn(me).Should().Be(photoId);
        me.GetProperty("name").GetString().Should().Be("Maria Lima");
        me.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).Should().Equal("professional");
        (await fixture.Database.Scalar<string>($"SELECT terms_version FROM identity.users WHERE id = '{person.UserId}'")).Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task WhatIsNotTheCroppedPhoto_IsRefusedWith400_AndNothingIsStored()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);

        foreach (var bytes in new[] { Photos.Png(2048), Photos.Jpeg(2048), [], new JpegFile().Tables().Frame(800, 600).Scan().End() })
        {
            var refused = await person.Client.UploadPhoto(person.AccessToken, bytes);
            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            Code(await Json(refused)).Should().Be("identity.photo.format_invalid");
        }

        var withoutTheFile = await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square(), field: "outro");
        withoutTheFile.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        FilesOf(person.UserId).Should().BeEmpty();
        (await Stored(person.UserId)).PhotoId.Should().BeNull();
    }

    [Fact]
    public async Task APhotoOverOneMegabyte_IsRefused_AndOneFarOverIsTurnedAwayBeforeBeingRead()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);

        var over = await person.Client.UploadPhoto(person.AccessToken, new byte[(1024 * 1024) + 1]);
        var farOver = await person.Client.UploadPhoto(person.AccessToken, new byte[3 * 1024 * 1024]);

        over.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(over)).Should().Be("identity.photo.too_large");
        farOver.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        FilesOf(person.UserId).Should().BeEmpty();
    }

    [Fact]
    public async Task WhoHasNotFinishedTheSignUp_Gets409()
    {
        var person = await MarketplaceSignIn.SignIn(Factory, startingRole: null);

        var refused = await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square());

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(await Json(refused)).Should().Be("identity.profile.incomplete");
        FilesOf(person.UserId).Should().BeEmpty();
    }

    [Fact]
    public async Task ManyPhotosAtTheSameTime_AllSucceed_AndOneFileIsLeft()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => person.Client.UploadPhoto(person.AccessToken, JpegFile.Square())));

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);

        // Uma limpeza que correu junto com outro envio pode ter deixado algo para a próxima: a próxima é esta.
        await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square());
        var (photoId, _) = await Stored(person.UserId);
        FilesOf(person.UserId).Should().Equal($"profile-photos/{person.UserId:N}/{photoId:N}");
    }

    [Fact]
    public async Task TheTeam_SeesThePhoto_TakesItDown_AndThePersonIsToldUntilTheySendAnother()
    {
        var person = await MarketplaceSignIn.SignIn(Factory, "professional");
        await AdminTestKit.SendForReview(person.Client, person.AccessToken);
        var photoId = PhotoIdIn(await Json(await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square())));
        var (admin, token) = await AnAdmin();

        var queue = await Json(await admin.Client.Get("/api/admin/verifications", token));
        var row = queue.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("userId").GetGuid() == person.UserId);
        PhotoIdIn(row).Should().Be(photoId);
        PhotoIdIn(await Json(await admin.Client.Get($"/api/admin/verifications/{person.UserId}", token))).Should().Be(photoId);
        var shown = await admin.Client.Get(Of(person.UserId), token);
        shown.StatusCode.Should().Be(HttpStatusCode.OK);
        shown.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await shown.Content.ReadAsByteArrayAsync()).Should().Equal(JpegFile.Square());

        var takenDown = await admin.Client.Delete(Of(person.UserId), token);

        takenDown.StatusCode.Should().Be(HttpStatusCode.NoContent);
        FilesOf(person.UserId).Should().BeEmpty();
        (await admin.Client.Get(Of(person.UserId), token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        PhotoIdIn(await Json(await admin.Client.Get($"/api/admin/verifications/{person.UserId}", token))).Should().BeNull();
        var me = await Json(await person.Client.Me(person.AccessToken));
        PhotoIdIn(me).Should().BeNull();
        me.GetProperty("photoRemovedByTeam").GetBoolean().Should().BeTrue();

        var another = await Json(await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square()));
        another.GetProperty("photoRemovedByTeam").GetBoolean().Should().BeFalse();
        (await Stored(person.UserId)).RemovedByTeam.Should().BeFalse();
    }

    [Fact]
    public async Task ThePanelRoutes_AreOnlyForTheTeam_AndNothingChangesWhenRefused()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square());
        var other = await MarketplaceSignIn.SignIn(Factory, "professional");

        (await other.Client.Get(Of(person.UserId), other.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await other.Client.Delete(Of(person.UserId), other.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await other.Client.Get(Of(person.UserId))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await other.Client.Delete(Of(person.UserId))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        FilesOf(person.UserId).Should().ContainSingle();
    }

    [Fact]
    public async Task ThePanel_AnswersNotFoundForSomeoneWhoDoesNotExist()
    {
        var (admin, token) = await AnAdmin();

        (await admin.Client.Get(Of(Guid.NewGuid()), token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.Delete(Of(Guid.NewGuid()), token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task WithoutALogin_OrWithATokenOfSomeoneWhoIsGone_TheOwnPhotoAnswers401()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        (await person.Client.Get(Mine)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await person.Client.UploadPhoto(null, JpegFile.Square())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await person.Client.Delete(Mine)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await fixture.Database.Execute($"DELETE FROM identity.user_sessions WHERE user_id = '{person.UserId}'; DELETE FROM identity.users WHERE id = '{person.UserId}'");

        (await person.Client.UploadPhoto(person.AccessToken, JpegFile.Square())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await person.Client.Delete(Mine, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        FilesOf(person.UserId).Should().BeEmpty();
    }

    [Fact]
    public void TheUploadRoute_IsRateLimitedAndHasABodyLimit_AndEveryRouteAsksForALogin()
    {
        var routes = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.TrimEnd('/') == Mine)
            .ToList();

        routes.Should().HaveCount(3);
        routes.Should().OnlyContain(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() != null);
        var upload = routes.Single(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("PUT"));
        upload.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName.Should().NotBeNullOrEmpty();
        upload.Metadata.GetMetadata<RequestBodyLimitMetadata>().Should().NotBeNull();
    }
}
