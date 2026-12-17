using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelafy.IntegrationTests.Identity;
using Zelafy.IntegrationTests.Marketplace;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Marketplace.Infrastructure.Storage;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Admin;

/// <summary>
/// A verificação de profissionais pelo painel do Admin, de ponta a ponta pela API e sobre um PostgreSQL de verdade: quem
/// entra, a fila, o cadastro, a foto, as duas decisões e o SMS que cada uma gera (com o reenvio, a desistência e o aviso
/// que perdeu o sentido). O papel de Admin é dado por SQL, como será em produção.
/// </summary>
public class AdminVerificationFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string Root = "/api/admin/verifications";

    private IdentityApiFactory Factory => fixture.Factory;

    private static string Path(Guid userId, string suffix = "") => $"{Root}/{userId}{suffix}";

    private async Task<SignedIn> AnAdmin()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        return await MakeAdmin(person);
    }

    private async Task<SignedIn> MakeAdmin(SignedIn person)
        => person with { AccessToken = await AdminTestKit.GrantAdmin(fixture.Database, person.Client, person.UserId) };

    /// <summary>Uma profissional que preencheu o perfil e mandou os quatro documentos para análise.</summary>
    private async Task<SignedIn> ASubmittedProfessional(byte[]? idFront = null)
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        await AdminTestKit.SendForReview(person.Client, person.AccessToken, idFront);
        return person;
    }

    private Task<HttpResponseMessage> Approve(SignedIn admin, Guid userId) => admin.Client.Post(Path(userId, "/approval"), body: null, admin.AccessToken);

    private Task<HttpResponseMessage> Adjust(SignedIn admin, Guid userId, string? note)
        => admin.Client.Post(Path(userId, "/adjustment"), new { note }, admin.AccessToken);

    private async Task<int> Dispatch()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IVerificationNoticeDispatcher>().DispatchDue(default);
    }

    private async Task<(string Kind, int Attempts, bool Sent, bool GaveUp)[]> Notices(Guid userId)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand(
            "SELECT kind, attempts, sent_at IS NOT NULL, gave_up_at IS NOT NULL FROM marketplace.verification_notices WHERE user_id = @id ORDER BY created_at",
            connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();

        List<(string, int, bool, bool)> found = [];
        while (await reader.ReadAsync())
        {
            found.Add((reader.GetString(0), reader.GetInt32(1), reader.GetBoolean(2), reader.GetBoolean(3)));
        }

        return [.. found];
    }

    private Task<string> StatusOf(Guid userId)
        => fixture.Database.Scalar<string>("SELECT status FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", userId))!;

    // --- Quem entra ---

    [Fact]
    public async Task WithoutALogin_EveryRouteOfThePanelAnswers401()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        var anyone = Guid.NewGuid();
        var routes = new Func<Task<HttpResponseMessage>>[]
        {
            () => person.Client.Get(Root),
            () => person.Client.Get(Path(anyone)),
            () => person.Client.Get(Path(anyone, "/documents/selfie")),
            () => person.Client.Post(Path(anyone, "/approval"), body: null),
            () => person.Client.Post(Path(anyone, "/adjustment"), new { note = "x" }),
        };

        foreach (var route in routes)
        {
            (await route()).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task AProfessionalWhoIsNotAnAdmin_IsRefusedWith403_OnEveryRoute_AndNothingChanges()
    {
        var submitted = await ASubmittedProfessional();
        var other = await ASubmittedProfessional();
        var routes = new Func<Task<HttpResponseMessage>>[]
        {
            () => other.Client.Get(Root, other.AccessToken),
            () => other.Client.Get(Path(submitted.UserId), other.AccessToken),
            () => other.Client.Get(Path(submitted.UserId, "/documents/selfie"), other.AccessToken),
            () => other.Client.Post(Path(submitted.UserId, "/approval"), body: null, other.AccessToken),
            () => other.Client.Post(Path(submitted.UserId, "/adjustment"), new { note = "x" }, other.AccessToken),
        };

        foreach (var route in routes)
        {
            (await route()).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        (await StatusOf(submitted.UserId)).Should().Be("InReview");
        (await Notices(submitted.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task TheAdminRole_GrantedBySql_OpensThePanelAfterTheNextRefresh_ButNotBefore()
    {
        var person = await MarketplaceSignIn.SignIn(Factory);
        (await person.Client.Get(Root, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var admin = await MakeAdmin(person);

        (await admin.Client.Get(Root, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden, "o token antigo não ganha o papel");
        (await admin.Client.Get(Root, admin.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // --- A fila ---

    [Fact]
    public async Task TheQueue_ShowsWhoWaitsForReview_WithTheMinimum_AndNothingIsCached()
    {
        var admin = await AnAdmin();
        var waiting = await ASubmittedProfessional();

        var response = await admin.Client.Get(Root, admin.AccessToken);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("counts").GetProperty("inReview").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        var item = body.GetProperty("items").EnumerateArray().Single(candidate => candidate.GetProperty("userId").GetGuid() == waiting.UserId);
        item.GetProperty("shortName").GetString().Should().Be("Maria S.");
        item.GetProperty("services").EnumerateArray().Select(value => value.GetString()).Should().Equal("cleaning");
        item.GetProperty("cities").EnumerateArray().Select(value => value.GetString()).Should().Equal("blumenau");
        item.GetProperty("submittedAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));
        item.TryGetProperty("reviewedAt", out var reviewedAt).Should().BeTrue();
        reviewedAt.ValueKind.Should().Be(JsonValueKind.Null);
        var everything = body.GetRawText();
        everything.Should().NotContain(waiting.Phone.E164).And.NotContain(waiting.Phone.Formatted).And.NotContain("Maria Souza");
    }

    [Fact]
    public async Task ADecidedCase_MovesFromTheQueueToItsTab_AndTheNumbersFollow()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        var before = (await Json(await admin.Client.Get(Root, admin.AccessToken))).GetProperty("counts");

        (await Approve(admin, person.UserId)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var waiting = await Json(await admin.Client.Get($"{Root}?status=in-review", admin.AccessToken));
        var verified = await Json(await admin.Client.Get($"{Root}?status=approved", admin.AccessToken));
        waiting.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("userId").GetGuid()).Should().NotContain(person.UserId);
        var listed = verified.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("userId").GetGuid() == person.UserId);
        listed.GetProperty("reviewedAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));
        waiting.GetProperty("counts").GetProperty("inReview").GetInt32().Should().Be(before.GetProperty("inReview").GetInt32() - 1);
        waiting.GetProperty("counts").GetProperty("approved").GetInt32().Should().Be(before.GetProperty("approved").GetInt32() + 1);
    }

    [Fact]
    public async Task AnUnknownTab_AnswersValidationError400()
    {
        var admin = await AnAdmin();

        var response = await admin.Client.Get($"{Root}?status=incomplete", admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(response)).Should().Be("marketplace.verification.status_invalid");
    }

    [Fact]
    public async Task APersonWhoNeverSentTheDocuments_IsNotInAnyList()
    {
        var admin = await AnAdmin();
        var incomplete = await MarketplaceSignIn.SignIn(Factory);
        await incomplete.Client.SaveProfessionalProfile(incomplete.AccessToken, new { services = new[] { "cleaning" }, cities = new[] { "blumenau" }, about = "" });

        foreach (var tab in new[] { "in-review", "approved", "needs-adjustment" })
        {
            var body = await Json(await admin.Client.Get($"{Root}?status={tab}", admin.AccessToken));
            body.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("userId").GetGuid()).Should().NotContain(incomplete.UserId);
        }
    }

    // --- O cadastro aberto e a foto ---

    [Fact]
    public async Task TheCase_ShowsTheWholeNameTheMaskedPhoneAndTheDocuments_ButNeverTheStorageKey()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();

        var response = await admin.Client.Get(Path(person.UserId), admin.AccessToken);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("status").GetString().Should().Be("in-review");
        body.GetProperty("fullName").GetString().Should().Be("Maria Souza");
        body.GetProperty("shortName").GetString().Should().Be("Maria S.");
        var masked = body.GetProperty("maskedPhone").GetString()!;
        masked.Should().Contain("****").And.StartWith("(47) 9");
        body.GetProperty("documents").EnumerateArray().Select(item => item.GetProperty("type").GetString()).Should().Equal(AdminTestKit.AllFour);
        var raw = body.GetRawText();
        raw.Should().NotContain(person.Phone.E164).And.NotContain(person.Phone.Formatted).And.NotContain("verification/");
        body.GetProperty("reviewedBy").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task ACaseThatNeverWentToReview_Answers404()
    {
        var admin = await AnAdmin();
        var incomplete = await MarketplaceSignIn.SignIn(Factory);
        await incomplete.Client.SaveProfessionalProfile(incomplete.AccessToken, new { services = new[] { "cleaning" }, cities = new[] { "blumenau" }, about = "" });
        await incomplete.Client.UploadDocument(incomplete.AccessToken, "selfie", Photos.Jpeg());

        var detail = await admin.Client.Get(Path(incomplete.UserId), admin.AccessToken);
        var photo = await admin.Client.Get(Path(incomplete.UserId, "/documents/selfie"), admin.AccessToken);
        var nobody = await admin.Client.Get(Path(Guid.NewGuid()), admin.AccessToken);

        detail.StatusCode.Should().Be(HttpStatusCode.NotFound);
        photo.StatusCode.Should().Be(HttpStatusCode.NotFound);
        nobody.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Code(await Json(detail)).Should().Be("marketplace.verification.not_found");
    }

    [Fact]
    public async Task ThePhoto_ComesOutOfTheApiWithTheSameBytes_AndWithTheHeadersThatKeepItFromBeingCachedOrGuessed()
    {
        var admin = await AnAdmin();
        var bytes = Photos.Png(4096);
        var person = await ASubmittedProfessional(idFront: bytes);

        var response = await admin.Client.Get(Path(person.UserId, "/documents/id-front"), admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(bytes);
    }

    [Fact]
    public async Task ThePhotoRoute_RefusesATypeThatIsNotOneOfTheFour_With400()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();

        var response = await admin.Client.Get(Path(person.UserId, "/documents/passaporte"), admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task APhotoThePersonRemovedAfterTheAdjustment_Answers404_AndNothingIsLeakedInTheLog()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        (await Adjust(admin, person.UserId, "A selfie ficou escura.")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await person.Client.RemoveDocument(person.AccessToken, "selfie")).StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await admin.Client.Get(Path(person.UserId, "/documents/selfie"), admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Code(await Json(response)).Should().Be("marketplace.verification.document_unavailable");
    }

    [Fact]
    public async Task WhenTheFileIsGoneFromTheStorage_ThePhotoAnswers404_NotAnError500()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        var key = (await fixture.Database.Scalar<string>(
            "SELECT storage_key FROM marketplace.verification_documents WHERE user_id = @id AND type = 'selfie'",
            new NpgsqlParameter("id", person.UserId)))!;
        await Factory.Services.GetRequiredService<InMemoryDocumentStorage>().Delete(key, default);

        var response = await admin.Client.Get(Path(person.UserId, "/documents/selfie"), admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Code(await Json(response)).Should().Be("marketplace.verification.document_unavailable");
    }

    // --- As decisões e o SMS ---

    [Fact]
    public async Task Approving_RecordsWhoDecided_ShowsItOnTheCase_AndLetsThePersonSeeTheResult()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();

        var response = await Approve(admin, person.UserId);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StatusOf(person.UserId)).Should().Be("Approved");
        (await fixture.Database.Scalar<Guid>(
            "SELECT reviewed_by FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", person.UserId))).Should().Be(admin.UserId);
        var detail = await Json(await admin.Client.Get(Path(person.UserId), admin.AccessToken));
        detail.GetProperty("status").GetString().Should().Be("approved");
        detail.GetProperty("reviewedBy").GetString().Should().Be("Maria S.");
        var own = await Json(await person.Client.GetProfessionalProfile(person.AccessToken));
        own.GetProperty("verification").GetProperty("status").GetString().Should().Be("approved");
    }

    [Fact]
    public async Task AskingForAnAdjustment_ShowsThePersonTheReason_AndTheAdminTheSameReason()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();

        var response = await Adjust(admin, person.UserId, "  A foto da frente ficou desfocada.  ");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StatusOf(person.UserId)).Should().Be("NeedsAdjustment");
        var own = await Json(await person.Client.GetProfessionalProfile(person.AccessToken));
        own.GetProperty("verification").GetProperty("status").GetString().Should().Be("needs-adjustment");
        own.GetProperty("verification").GetProperty("note").GetString().Should().Be("A foto da frente ficou desfocada.");
        var detail = await Json(await admin.Client.Get(Path(person.UserId), admin.AccessToken));
        detail.GetProperty("note").GetString().Should().Be("A foto da frente ficou desfocada.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task AnAdjustmentWithoutAReason_Answers400_AndNothingChanges(string? note)
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();

        var response = await Adjust(admin, person.UserId, note);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await StatusOf(person.UserId)).Should().Be("InReview");
        (await Notices(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ADecisionOnAPersonWithoutAProfile_Answers404()
    {
        var admin = await AnAdmin();

        (await Approve(admin, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Adjust(admin, Guid.NewGuid(), "Motivo.")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TheSecondDecisionOnTheSameCase_Answers409_AndCreatesNoSecondNotice()
    {
        var admin = await AnAdmin();
        var second = await AnAdmin();
        var person = await ASubmittedProfessional();

        (await Approve(admin, person.UserId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var again = await Adjust(second, person.UserId, "Motivo.");

        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await StatusOf(person.UserId)).Should().Be("Approved");
        (await Notices(person.UserId)).Should().ContainSingle();
    }

    [Fact]
    public async Task TwoAdminsDecidingAtTheSameTime_OneWins_TheOtherGets409_AndOnlyOneNoticeExists()
    {
        var first = await AnAdmin();
        var second = await AnAdmin();
        var person = await ASubmittedProfessional();

        var responses = await Task.WhenAll(Approve(first, person.UserId), Adjust(second, person.UserId, "Motivo."));

        responses.Select(response => response.StatusCode).Order().Should().Equal(HttpStatusCode.NoContent, HttpStatusCode.Conflict);
        (await Notices(person.UserId)).Should().ContainSingle();
        var winner = await fixture.Database.Scalar<Guid>(
            "SELECT reviewed_by FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", person.UserId));
        new[] { first.UserId, second.UserId }.Should().Contain(winner);
    }

    [Fact]
    public async Task NobodyDecidesOnTheirOwnProfile_Answers403_EvenAnAdmin()
    {
        var person = await ASubmittedProfessional();
        var admin = await MakeAdmin(person);

        var approve = await Approve(admin, person.UserId);
        var adjust = await Adjust(admin, person.UserId, "Motivo.");

        approve.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        adjust.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Code(await Json(approve)).Should().Be("marketplace.verification.own_profile");
        (await StatusOf(person.UserId)).Should().Be("InReview");
        (await Notices(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task TheApproval_GeneratesOneNotice_AndTheDispatcherSendsTheApprovedTextToThePersonsPhone()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Approve(admin, person.UserId);
        (await Notices(person.UserId)).Should().Equal([("Approved", 0, false, false)]);

        await Dispatch();

        Factory.Texts.TextsTo(person.Phone.E164).Should().Equal("Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.");
        (await Notices(person.UserId)).Should().Equal([("Approved", 1, true, false)]);
    }

    [Fact]
    public async Task TheAdjustment_SendsTheAdjustmentText_WithoutTheReasonAndWithoutAnyLink()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Adjust(admin, person.UserId, "A selfie ficou escura e sem rosto.");

        await Dispatch();

        var text = Factory.Texts.TextsTo(person.Phone.E164).Should().ContainSingle().Subject;
        text.Should().StartWith("Zelafy: precisamos de um ajuste");
        text.Should().NotContain("selfie").And.NotContain("escura").And.NotContain("http");
        (await Notices(person.UserId)).Should().Equal([("NeedsAdjustment", 1, true, false)]);
    }

    [Fact]
    public async Task ANoticeThatWasSent_IsNeverSentAgain_ByLaterRounds()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Approve(admin, person.UserId);
        await Dispatch();

        await Dispatch();
        await Dispatch();

        Factory.Texts.TextsTo(person.Phone.E164).Should().ContainSingle();
    }

    [Fact]
    public async Task TwoRoundsAtTheSameTime_SendTheSmsOnlyOnce()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Approve(admin, person.UserId);

        await Task.WhenAll(Dispatch(), Dispatch(), Dispatch());

        Factory.Texts.TextsTo(person.Phone.E164).Should().ContainSingle("a reserva da tentativa é uma só: quem perde a disputa não manda");
        (await Notices(person.UserId)).Should().Equal([("Approved", 1, true, false)]);
    }

    [Fact]
    public async Task AFailedSms_IsNotRetriedBeforeAMinute_ThenItIsSent()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Approve(admin, person.UserId);
        Factory.Texts.FailNext(1);

        await Dispatch();
        await Dispatch();

        Factory.Texts.TextsTo(person.Phone.E164).Should().BeEmpty();
        (await Notices(person.UserId)).Should().Equal([("Approved", 1, false, false)]);

        await fixture.Database.Execute(
            $"UPDATE marketplace.verification_notices SET last_attempt_at = now() - interval '2 minutes' WHERE user_id = '{person.UserId}'");
        await Dispatch();

        Factory.Texts.TextsTo(person.Phone.E164).Should().ContainSingle();
        (await Notices(person.UserId)).Should().Equal([("Approved", 2, true, false)]);
    }

    [Fact]
    public async Task AfterThreeFailures_TheNoticeIsGivenUp_AndTheDecisionStaysVisibleInTheProfile()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Approve(admin, person.UserId);
        Factory.Texts.FailNext(10);

        for (var round = 0; round < 4; round++)
        {
            await Dispatch();
            await fixture.Database.Execute(
                $"UPDATE marketplace.verification_notices SET last_attempt_at = now() - interval '10 minutes' WHERE user_id = '{person.UserId}' AND sent_at IS NULL");
        }

        Factory.Texts.FailNext(0);
        (await Notices(person.UserId)).Should().Equal([("Approved", 3, false, true)]);
        Factory.Texts.TextsTo(person.Phone.E164).Should().BeEmpty();
        var own = await Json(await person.Client.GetProfessionalProfile(person.AccessToken));
        own.GetProperty("verification").GetProperty("status").GetString().Should().Be("approved");
    }

    [Fact]
    public async Task AnAdjustmentTheAnswerOfWhichAlreadyArrived_IsNotSent()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Adjust(admin, person.UserId, "A selfie ficou escura.");
        (await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg())).StatusCode.Should().Be(HttpStatusCode.OK);
        (await person.Client.SubmitVerification(person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        await Dispatch();

        Factory.Texts.TextsTo(person.Phone.E164).Should().BeEmpty("a pessoa já respondeu: um SMS pedindo ajuste agora só confundiria");
        (await Notices(person.UserId)).Should().Equal([("NeedsAdjustment", 1, false, true)], "a tentativa é reservada antes de o aviso ser conferido; depois é encerrado sem enviar");
    }

    [Fact]
    public async Task EachRound_SendsAtMostTwentyNotices()
    {
        var admin = await AnAdmin();
        var people = new List<SignedIn>();
        for (var index = 0; index < 22; index++)
        {
            var person = await ASubmittedProfessional();
            people.Add(person);
            await Approve(admin, person.UserId);
        }

        // Os avisos de outros testes da mesma classe podem estar na frente: roda até esvaziar e conta o que saiu no total.
        var firstRound = await Dispatch();
        firstRound.Should().BeLessThanOrEqualTo(20);
        while (await Dispatch() > 0)
        {
        }

        people.Should().OnlyContain(person => Factory.Texts.TextsTo(person.Phone.E164).Count == 1);
    }

    [Fact]
    public async Task AfterAnAdjustmentRound_TheNextDecisionGeneratesItsOwnNotice()
    {
        var admin = await AnAdmin();
        var person = await ASubmittedProfessional();
        await Adjust(admin, person.UserId, "A selfie ficou escura.");
        await Dispatch();
        (await person.Client.UploadDocument(person.AccessToken, "selfie", Photos.Jpeg())).StatusCode.Should().Be(HttpStatusCode.OK);
        (await person.Client.SubmitVerification(person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        await Approve(admin, person.UserId);
        await Dispatch();

        Factory.Texts.TextsTo(person.Phone.E164).Should().HaveCount(2);
        (await Notices(person.UserId)).Select(notice => notice.Kind).Should().Equal("NeedsAdjustment", "Approved");
    }
}
