using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure.Storage;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>
/// O passo 2 do "Atender pelo Zelafy" de ponta a ponta pela API, sobre um PostgreSQL de verdade: enviar, trocar e
/// tirar a foto de cada documento, mandar para análise, as travas de cada estado, as barreiras (login, perfil,
/// formato, tamanho) e os pedidos simultâneos.
/// </summary>
public class VerificationFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    private IdentityApiFactory Factory => fixture.Factory;

    private InMemoryDocumentStorage Storage => Factory.Services.GetRequiredService<InMemoryDocumentStorage>();

    private sealed record StoredDocument(string Type, string Key, string ContentType, long SizeBytes, string FileName);

    // Uma pessoa que já preencheu o passo 1: o perfil de profissional existe, e é com ele que a verificação começa.
    private async Task<SignedIn> AProfessional()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        var saved = await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            new { services = new[] { "cleaning" }, cities = new[] { "blumenau" }, about = "" });
        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        return person;
    }

    private async Task UploadAllFour(SignedIn person)
    {
        foreach (var type in AllFour)
        {
            (await person.Client.UploadDocument(person.AccessToken, type, Photos.Jpeg())).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    private async Task<List<StoredDocument>> Documents(Guid userId)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand(
            "SELECT type, storage_key, content_type, size_bytes, file_name FROM marketplace.verification_documents WHERE user_id = @id ORDER BY type",
            connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();

        List<StoredDocument> found = [];
        while (await reader.ReadAsync())
        {
            found.Add(new StoredDocument(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3), reader.GetString(4)));
        }

        return found;
    }

    private async Task<(string Status, string Note, DateTimeOffset? SubmittedAt, DateTimeOffset? ReviewedAt)> Verification(Guid userId)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand(
            "SELECT status, review_note, submitted_at, reviewed_at FROM marketplace.professional_profiles WHERE user_id = @id", connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue();

        return (
            reader.GetString(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3));
    }

    private async Task<long> PendingDiscards(Guid userId)
        => await fixture.Database.Scalar<long>(
            "SELECT count(*) FROM marketplace.discarded_documents WHERE storage_key LIKE @prefix",
            new NpgsqlParameter("prefix", $"verification/{userId:N}/%"));

    private async Task SetVerification(Guid userId, string status, string note = "")
        => await fixture.Database.Execute(
            $"UPDATE marketplace.professional_profiles SET status = '{status}', review_note = '{note}', reviewed_at = now() WHERE user_id = '{userId}'");

    private static string[] Types(JsonElement verification)
        => [.. verification.GetProperty("documents").EnumerateArray().Select(item => item.GetProperty("type").GetString()!)];

    [Fact]
    public async Task TheFirstPhoto_IsStored_AndTheAnswerShowsTheVerification()
    {
        var person = await AProfessional();
        var bytes = Photos.Jpeg(2048);

        var response = await person.Client.UploadDocument(person.AccessToken, "id-front", bytes, "rg-frente.jpg");
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("status").GetString().Should().Be("incomplete");
        body.GetProperty("note").GetString().Should().BeEmpty();
        var shown = body.GetProperty("documents").EnumerateArray().Should().ContainSingle().Subject;
        shown.GetProperty("type").GetString().Should().Be("id-front");
        shown.GetProperty("fileName").GetString().Should().Be("rg-frente.jpg");
        shown.GetProperty("sizeBytes").GetInt64().Should().Be(2048);
        shown.GetProperty("uploadedAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));

        var stored = (await Documents(person.UserId)).Should().ContainSingle().Subject;
        stored.Key.Should().StartWith($"verification/{person.UserId:N}/id-front/");
        stored.ContentType.Should().Be("image/jpeg");
        stored.SizeBytes.Should().Be(2048);
        Storage.Read(stored.Key).Should().Equal(bytes);
    }

    [Fact]
    public async Task TheTypeOfThePhoto_ComesFromItsBytes_NotFromWhatTheBrowserSays()
    {
        var person = await AProfessional();

        var response = await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Png(), "selfie.jpg", contentType: "image/jpeg");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Documents(person.UserId)).Should().ContainSingle().Which.ContentType.Should().Be("image/png");
    }

    [Fact]
    public async Task TheKeyIsMadeBySystem_AndTheNameThePersonGaveOnlyShowsOnScreen()
    {
        var person = await AProfessional();

        var response = await person.Client.UploadDocument(person.AccessToken, "id-back", Photos.Jpeg(), @"..\..\etc/passwd.jpg");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = (await Documents(person.UserId)).Should().ContainSingle().Subject;
        stored.Key.Should().NotContain("passwd").And.NotContain("..");
        stored.FileName.Should().Be("passwd.jpg");
    }

    [Fact]
    public async Task SendingAgain_ReplacesThePhoto_AndTheOldFileIsErasedAfterwards()
    {
        var person = await AProfessional();
        await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(100), "antiga.jpg");
        var oldKey = (await Documents(person.UserId)).Single().Key;
        Storage.Read(oldKey).Should().NotBeNull();

        var response = await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Png(300), "nova.png");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = (await Documents(person.UserId)).Should().ContainSingle().Subject;
        stored.Key.Should().NotBe(oldKey);
        stored.ContentType.Should().Be("image/png");
        stored.FileName.Should().Be("nova.png");
        Storage.Read(stored.Key).Should().HaveCount(300);
        Storage.Read(oldKey).Should().BeNull("a foto trocada não fica guardada");
        (await PendingDiscards(person.UserId)).Should().Be(0);
    }

    [Fact]
    public async Task RemovingAPhoto_TakesItOffTheVerification_AndErasesTheFile()
    {
        var person = await AProfessional();
        await UploadAllFour(person);
        var key = (await Documents(person.UserId)).Single(item => item.Type == "selfie").Key;

        var response = await person.Client.RemoveDocument(person.AccessToken, "selfie");
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Types(body).Should().Equal("id-front", "id-back", "proof-of-address");
        (await Documents(person.UserId)).Should().HaveCount(3).And.NotContain(item => item.Type == "selfie");
        Storage.Read(key).Should().BeNull();
        (await PendingDiscards(person.UserId)).Should().Be(0);
    }

    [Fact]
    public async Task RemovingWhatWasNeverSent_IsNotAnError()
    {
        var person = await AProfessional();
        await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg());

        var response = await person.Client.RemoveDocument(person.AccessToken, "selfie");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Types(await Json(response)).Should().Equal("id-front");
    }

    [Fact]
    public async Task TheProfileAnswersShowTheVerification_AndSavingTheProfileAgainKeepsIt()
    {
        var person = await AProfessional();
        await person.Client.UploadDocument(person.AccessToken, "proof-of-address", Photos.Jpeg(), "conta.jpg");
        await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(), "rg.jpg");

        var read = await Json(await person.Client.GetProfessionalProfile(person.AccessToken));
        var saved = await Json(await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            new { services = new[] { "painting" }, cities = new[] { "itajai" }, about = "Outro texto." }));

        foreach (var body in new[] { read, saved })
        {
            var verification = body.GetProperty("verification");
            verification.GetProperty("status").GetString().Should().Be("incomplete");
            Types(verification).Should().Equal("id-front", "proof-of-address");
        }

        saved.GetProperty("about").GetString().Should().Be("Outro texto.");
    }

    [Fact]
    public async Task ANewProfile_StartsWithTheVerificationOpenAndEmpty()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);

        var saved = await Json(await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            new { services = new[] { "cleaning" }, cities = new[] { "blumenau" }, about = "" }));

        var verification = saved.GetProperty("verification");
        verification.GetProperty("status").GetString().Should().Be("incomplete");
        verification.GetProperty("note").GetString().Should().BeEmpty();
        verification.GetProperty("documents").GetArrayLength().Should().Be(0);
        (await Verification(person.UserId)).Status.Should().Be("Incomplete");
    }

    [Fact]
    public async Task WithTheFourDocuments_ThePersonSubmitsForReview()
    {
        var person = await AProfessional();
        await UploadAllFour(person);

        var response = await person.Client.SubmitVerification(person.AccessToken);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("status").GetString().Should().Be("in-review");
        Types(body).Should().Equal(AllFour);
        var stored = await Verification(person.UserId);
        stored.Status.Should().Be("InReview");
        stored.SubmittedAt.Should().NotBeNull();
        stored.ReviewedAt.Should().BeNull();
    }

    [Fact]
    public async Task WithADocumentMissing_NothingIsSubmitted()
    {
        var person = await AProfessional();
        await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg());
        await person.Client.UploadDocument(person.AccessToken, "id-back", Photos.Jpeg());

        var response = await person.Client.SubmitVerification(person.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(response)).Should().Be("marketplace.verification.documents_missing");
        (await Verification(person.UserId)).Status.Should().Be("Incomplete");
    }

    [Fact]
    public async Task WhileInReview_EverythingIsLocked_AndNothingChanges()
    {
        var person = await AProfessional();
        await UploadAllFour(person);
        await person.Client.SubmitVerification(person.AccessToken);
        var before = await Documents(person.UserId);

        var upload = await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg(500));
        var remove = await person.Client.RemoveDocument(person.AccessToken, "selfie");
        var again = await person.Client.SubmitVerification(person.AccessToken);

        foreach (var response in new[] { upload, remove, again })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            Code(await Json(response)).Should().Be("marketplace.verification.locked");
        }

        (await Documents(person.UserId)).Should().BeEquivalentTo(before);
        (await Verification(person.UserId)).Status.Should().Be("InReview");
        Storage.Read(before.Single(item => item.Type == "selfie").Key).Should().NotBeNull();
    }

    [Fact]
    public async Task WhenApproved_TheDocumentsStayLocked()
    {
        var person = await AProfessional();
        await UploadAllFour(person);
        await person.Client.SubmitVerification(person.AccessToken);
        await SetVerification(person.UserId, "Approved");

        var upload = await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg());
        var read = await Json(await person.Client.GetProfessionalProfile(person.AccessToken));

        upload.StatusCode.Should().Be(HttpStatusCode.Conflict);
        read.GetProperty("verification").GetProperty("status").GetString().Should().Be("approved");
    }

    [Fact]
    public async Task AfterAnAdjustmentIsRequested_ThePersonSeesTheReason_FixesAPhotoAndSubmitsAgain()
    {
        var person = await AProfessional();
        await UploadAllFour(person);
        await person.Client.SubmitVerification(person.AccessToken);
        await SetVerification(person.UserId, "NeedsAdjustment", "A selfie ficou escura.");

        var seen = (await Json(await person.Client.GetProfessionalProfile(person.AccessToken))).GetProperty("verification");
        seen.GetProperty("status").GetString().Should().Be("needs-adjustment");
        seen.GetProperty("note").GetString().Should().Be("A selfie ficou escura.");

        (await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg(900))).StatusCode.Should().Be(HttpStatusCode.OK);
        var resubmitted = await person.Client.SubmitVerification(person.AccessToken);

        resubmitted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(resubmitted)).GetProperty("status").GetString().Should().Be("in-review");
        var stored = await Verification(person.UserId);
        stored.Status.Should().Be("InReview");
        stored.Note.Should().BeEmpty("o motivo some quando a pessoa manda de novo");
        stored.ReviewedAt.Should().BeNull();
    }

    [Theory]
    [InlineData("%PDF-1.7 isto não é uma foto")]
    [InlineData("GIF89a......")]
    [InlineData("<html></html>")]
    public async Task AFileThatIsNotJpegOrPng_IsRefused_WhateverItsNameAndLabelSay(string content)
    {
        var person = await AProfessional();

        var response = await person.Client.UploadDocument(person.AccessToken, "id-front", Encoding.Latin1.GetBytes(content), "foto.jpg", "image/jpeg");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(response)).Should().Be("marketplace.document.format_invalid");
        (await Documents(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task AnEmptyFile_AndARequestWithoutTheFileField_AreRefusedAsNotAPhoto()
    {
        var person = await AProfessional();

        var empty = await person.Client.UploadDocument(person.AccessToken, "id-front", []);
        var wrongField = await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(), field: "photo");

        foreach (var response in new[] { empty, wrongField })
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            Code(await Json(response)).Should().Be("marketplace.document.format_invalid");
        }

        (await Documents(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task APhotoOfExactlyTenMegabytes_IsAccepted_AndOneByteMoreIsRefused()
    {
        var person = await AProfessional();
        const int Limit = 10 * 1024 * 1024;

        var exact = await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(Limit));
        var over = await person.Client.UploadDocument(person.AccessToken, "id-back", Photos.Jpeg(Limit + 1));

        exact.StatusCode.Should().Be(HttpStatusCode.OK);
        over.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(over)).Should().Be("marketplace.document.too_large");
        (await Documents(person.UserId)).Should().ContainSingle().Which.SizeBytes.Should().Be(Limit);
    }

    [Fact]
    public async Task ARequestFarOverTheLimit_IsTurnedAwayBeforeBeingRead()
    {
        var person = await AProfessional();

        var response = await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(12 * 1024 * 1024));

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        Code(await Json(response)).Should().Be("http.payload_too_large");
        (await Documents(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ABodyThatIsNotAForm_IsRefused_WithAProblemAnswer()
    {
        var person = await AProfessional();
        using var http = Factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/marketplace/professional-profile/documents/id-front")
        {
            Content = JsonContent.Create(new { file = "oi" }),
        };
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {person.AccessToken}");

        var response = await http.SendAsync(request);

        ((int)response.StatusCode).Should().BeInRange(400, 415);
        response.StatusCode.Should().NotBe(HttpStatusCode.InternalServerError);
        (await Documents(person.UserId)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("passport")]
    [InlineData("ID-FRONT")]
    [InlineData("selfie%20")]
    public async Task ATypeOutsideTheList_IsRefused_OnEveryRoute(string type)
    {
        var person = await AProfessional();

        var upload = await person.Client.UploadDocument(person.AccessToken, type, Photos.Jpeg());
        var remove = await person.Client.RemoveDocument(person.AccessToken, type);

        foreach (var response in new[] { upload, remove })
        {
            var body = await Json(response);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            Code(body).Should().Be("validation.failed");
            body.GetProperty("errors").EnumerateObject().Select(property => property.Name.ToLowerInvariant()).Should().Contain("type");
        }

        (await Documents(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task WithoutALogin_EveryRouteAnswers401()
    {
        var client = LoginClient.For(Factory);

        var upload = await client.UploadDocument(null, "id-front", Photos.Jpeg());
        var remove = await client.RemoveDocument(null, "id-front");
        var submit = await client.SubmitVerification(null);

        foreach (var response in new[] { upload, remove, submit })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task WithoutTheProfileOfStep1_EveryRouteAnswers404_AndNothingIsStored()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);

        var upload = await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg());
        var remove = await person.Client.RemoveDocument(person.AccessToken, "id-front");
        var submit = await person.Client.SubmitVerification(person.AccessToken);

        foreach (var response in new[] { upload, remove, submit })
        {
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            Code(await Json(response)).Should().Be("marketplace.professional_profile.not_found");
        }

        (await Documents(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task EachPerson_OnlySeesAndChangesTheirOwnDocuments()
    {
        var first = await AProfessional();
        var second = await AProfessional();
        await first.Client.UploadDocument(first.AccessToken, "id-front", Photos.Jpeg(111), "do-primeiro.jpg");
        await second.Client.UploadDocument(second.AccessToken, "id-front", Photos.Jpeg(222), "do-segundo.jpg");

        await second.Client.RemoveDocument(second.AccessToken, "id-front");
        var seenByFirst = (await Json(await first.Client.GetProfessionalProfile(first.AccessToken))).GetProperty("verification");

        Types(seenByFirst).Should().Equal("id-front");
        seenByFirst.GetProperty("documents")[0].GetProperty("fileName").GetString().Should().Be("do-primeiro.jpg");
        (await Documents(first.UserId)).Should().ContainSingle();
        (await Documents(second.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ManyUploadsOfTheSameDocumentAtTheSameTime_AllSucceed_AndLeaveOneRowAndOneFile()
    {
        var person = await AProfessional();
        const int Parallel = 8;

        var responses = await ConcurrentRequests.InParallel(
            Parallel,
            index => person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(1000 + index), $"foto-{index}.jpg"));

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);
        var stored = (await Documents(person.UserId)).Should().ContainSingle().Subject;
        Storage.Read(stored.Key).Should().HaveCount((int)stored.SizeBytes, "o arquivo guardado é o mesmo da linha, nunca uma mistura");
        (await PendingDiscards(person.UserId)).Should().Be(0);
        Storage.KeysOf(person.UserId).Should().ContainSingle("as fotos trocadas foram todas apagadas").Which.Should().Be(stored.Key);
    }

    [Fact]
    public async Task ManySubmitsAtTheSameTime_OnlyOnePasses_TheOthersFindItLocked()
    {
        var person = await AProfessional();
        await UploadAllFour(person);

        var responses = await ConcurrentRequests.InParallel(5, _ => person.Client.SubmitVerification(person.AccessToken));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.Conflict).Should().Be(4);
        (await Verification(person.UserId)).Status.Should().Be("InReview");
    }

    [Fact]
    public async Task APhotoSentWhileSubmitting_EitherCountsOrIsRefused_NeverSlipsInAfterTheSubmit()
    {
        var person = await AProfessional();
        await UploadAllFour(person);
        var before = (await Documents(person.UserId)).Single(item => item.Type == "selfie").Key;

        var responses = await ConcurrentRequests.InParallel(
            2,
            index => index == 0
                ? person.Client.SubmitVerification(person.AccessToken)
                : person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg(777)));

        responses[0].StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = (await Documents(person.UserId)).Single(item => item.Type == "selfie");
        if (responses[1].StatusCode == HttpStatusCode.Conflict)
        {
            stored.Key.Should().Be(before, "a foto que chegou depois do envio para análise foi recusada, e a antiga ficou");
        }
        else
        {
            responses[1].StatusCode.Should().Be(HttpStatusCode.OK);
            stored.SizeBytes.Should().Be(777, "a foto que chegou antes do envio para análise é a que foi analisada");
        }

        (await Verification(person.UserId)).Status.Should().Be("InReview");
        Storage.Read(stored.Key).Should().NotBeNull();
    }

    [Fact]
    public async Task TheLogs_NeverHoldTheNameOrTheKeyOfTheFiles()
    {
        var person = await AProfessional();
        await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(), "rg-do-fulano-de-tal.jpg");
        await person.Client.UploadDocument(person.AccessToken, "id-front", Photos.Jpeg(), "rg-do-fulano-de-tal-2.jpg");
        await person.Client.RemoveDocument(person.AccessToken, "id-front");

        var everything = string.Join('\n', Factory.Logs.Events.Select(logEvent => logEvent.Json()));

        everything.Should().NotContain("fulano").And.NotContain("verification/").And.NotContain(person.UserId.ToString("N"));
    }

    [Fact]
    public async Task LockingTheProfile_MakesASecondCallerWaitForTheEndOfTheFirstTransaction_ButNeverBlocksPlainReads()
    {
        var person = await AProfessional();
        using var first = Factory.Services.CreateScope();
        using var second = Factory.Services.CreateScope();
        var firstWork = first.ServiceProvider.GetRequiredService<IAtomicWork>();
        var secondWork = second.ServiceProvider.GetRequiredService<IAtomicWork>();
        var firstProfiles = first.ServiceProvider.GetRequiredService<IProfessionalProfileRepository>();
        var secondProfiles = second.ServiceProvider.GetRequiredService<IProfessionalProfileRepository>();
        await firstWork.Begin(default);
        await secondWork.Begin(default);
        (await firstProfiles.FindForUpdate(person.UserId, default)).Should().NotBeNull();

        var read = await secondProfiles.Find(person.UserId, default).WaitAsync(TimeSpan.FromSeconds(10));
        var waiting = secondProfiles.FindForUpdate(person.UserId, default);
        await Task.Delay(700);

        read.Should().NotBeNull("quem só lê não espera por quem travou");
        waiting.IsCompleted.Should().BeFalse("o perfil está travado pela primeira transação");

        await firstWork.Commit(default);

        (await waiting.WaitAsync(TimeSpan.FromSeconds(10))).Should().NotBeNull();
        await secondWork.Rollback(default);
    }

    [Fact]
    public async Task LockingAProfileThatDoesNotExist_FindsNothing()
    {
        using var scope = Factory.Services.CreateScope();
        var work = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
        await work.Begin(default);

        var found = await scope.ServiceProvider.GetRequiredService<IProfessionalProfileRepository>().FindForUpdate(Guid.NewGuid(), default);

        found.Should().BeNull();
        await work.Rollback(default);
    }

    [Theory]
    [InlineData("PUT", "/api/marketplace/professional-profile/documents/{type}")]
    [InlineData("DELETE", "/api/marketplace/professional-profile/documents/{type}")]
    [InlineData("POST", "/api/marketplace/professional-profile/verification")]
    public void TheNewRoutes_DeclareThatTheyRequireAuthorization(string method, string route)
    {
        var endpoints = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText == route)
            .Where(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method))
            .ToList();

        endpoints.Should().ContainSingle();
        endpoints.Single().Metadata.GetMetadata<IAuthorizeData>().Should().NotBeNull();
    }

    [Fact]
    public void TheUploadRoute_IsRateLimitedAndHasABodyLimit()
    {
        var endpoint = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(item => item.RoutePattern.RawText == "/api/marketplace/professional-profile/documents/{type}"
                && item.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("PUT"));

        endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()!.PolicyName.Should().Be("document-upload");
        endpoint.Metadata.OfType<Zelafy.Api.Http.RequestBodyLimitMetadata>().Should().ContainSingle()
            .Which.MaxBytes.Should().BeGreaterThan(10L * 1024 * 1024).And.BeLessThan(11L * 1024 * 1024);
    }
}
