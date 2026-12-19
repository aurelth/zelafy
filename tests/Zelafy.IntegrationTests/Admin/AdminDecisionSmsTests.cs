using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Admin;

/// <summary>A rotina de avisos ligada de verdade: roda sozinha, a cada segundo, e manda o SMS sem ninguém chamar o despachante.</summary>
public sealed class NoticeRoutineFixture : IdentityApiFixture
{
    protected override IReadOnlyDictionary<string, string?>? Settings { get; } = new Dictionary<string, string?>
    {
        ["Marketplace:Notices:PollInterval"] = "00:00:01",
    };
}

public class AdminDecisionRoutineTests(NoticeRoutineFixture fixture) : IClassFixture<NoticeRoutineFixture>
{
    [Fact]
    public async Task TheRoutine_SendsTheSmsOfADecisionOnItsOwn_WithinSeconds_AndOnlyOnce()
    {
        var factory = fixture.Factory;
        var person = await Marketplace.MarketplaceSignIn.SignIn(factory);
        await AdminTestKit.SendForReview(person.Client, person.AccessToken);
        var admin = await Marketplace.MarketplaceSignIn.SignIn(factory);
        var token = await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId);

        var approved = await admin.Client.Post($"/api/admin/verifications/{person.UserId}/approval", body: null, token);

        approved.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await Wait.Until(() => factory.Texts.TextsTo(person.Phone.E164).Count > 0, "a rotina mandar o SMS sozinha", timeoutMilliseconds: 15_000);
        await Task.Delay(2_500);
        factory.Texts.TextsTo(person.Phone.E164).Should().Equal("Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.");
    }
}

/// <summary>O SMS da decisão pelo Brevo (de mentira) de ponta a ponta: o texto, o remetente, a chave e o que não vai para o log.</summary>
public class AdminDecisionSmsThroughBrevoTests(BrevoApiFixture fixture) : IClassFixture<BrevoApiFixture>
{
    private BrevoStub Brevo => fixture.Brevo;

    private async Task<(LoginClient Client, (string Formatted, string E164) Phone, string Token, Guid UserId)> SignIn()
    {
        var phone = TestPhones.New();
        var client = new LoginClient(fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false }));
        (await client.RequestCode(phone.Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
        var verified = await client.Verify(phone.Formatted, Brevo.LastCodeSentTo(phone.E164));
        var token = (await Json(verified)).GetProperty("accessToken").GetString()!;
        var completed = await client.Profile(token, new { name = "Carlos Dias de Souza", role = "professional", acceptedTerms = true });
        completed.StatusCode.Should().Be(HttpStatusCode.OK);
        token = (await Json(completed)).GetProperty("accessToken").GetString()!;
        var userId = Guid.Parse(new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(token).Subject);
        return (client, phone, token, userId);
    }

    [Fact]
    public async Task TheDecision_IsTextedThroughBrevo_WithTheRightRecipientSenderAndText_AndTheLogsStayClean()
    {
        var person = await SignIn();
        await AdminTestKit.SendForReview(person.Client, person.Token);
        var admin = await SignIn();
        var adminToken = await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId);
        Brevo.Status = HttpStatusCode.Created;
        Brevo.ResponseBody = """{"messageId":7777}""";

        (await admin.Client.Post($"/api/admin/verifications/{person.UserId}/adjustment", new { note = "A selfie ficou escura." }, adminToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<IVerificationNoticeDispatcher>().DispatchDue(default)).Should().BeGreaterThanOrEqualTo(1);
        }

        var recipient = person.Phone.E164[1..];
        var sms = Brevo.Requests.Should().ContainSingle(request => request.Recipient == recipient && request.Content.Contains("ajuste", StringComparison.Ordinal)).Subject;
        sms.Uri.Should().Be(new Uri("https://api.brevo.com/v3/transactionalSMS/send"));
        sms.ApiKey.Should().Be(BrevoApiFactory.ApiKey);
        sms.Sender.Should().Be("Zelafy");
        sms.Content.Should().Be("Zelafy: precisamos de um ajuste nos seus documentos. Abra o Zelafy, veja o motivo e envie as fotos de novo.");
        sms.Content.Length.Should().BeLessThanOrEqualTo(160);

        var logs = string.Join('\n', fixture.Factory.Logs.Events.Select(Zelafy.IntegrationTests.LogEventExtensions.Json));
        logs.Should().Contain("7777", "o envio aceito deixa o messageId");
        logs.Should().NotContain(person.Phone.E164).And.NotContain(person.Phone.Formatted).And.NotContain(BrevoApiFactory.ApiKey);
        logs.Should().NotContain("precisamos de um ajuste", "o texto do SMS não vai para o log");
        logs.Should().NotContain("selfie ficou escura", "o motivo do ajuste não vai para o log");
        logs.Should().NotContain("Carlos Dias", "o nome da pessoa não vai para o log");
    }

    [Fact]
    public async Task WhenBrevoRefusesTheDecisionSms_TheDecisionStands_AndTheNoticeWaitsForTheNextTry()
    {
        var person = await SignIn();
        await AdminTestKit.SendForReview(person.Client, person.Token);
        var admin = await SignIn();
        var adminToken = await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId);
        Brevo.Status = HttpStatusCode.ServiceUnavailable;
        Brevo.ResponseBody = """{"code":"service_unavailable","message":"fora do ar"}""";

        var decided = await admin.Client.Post($"/api/admin/verifications/{person.UserId}/approval", body: null, adminToken);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IVerificationNoticeDispatcher>().DispatchDue(default);
        }

        decided.StatusCode.Should().Be(HttpStatusCode.NoContent, "a decisão não depende de o SMS sair");
        var own = await Json(await person.Client.GetProfessionalProfile(person.Token));
        own.GetProperty("verification").GetProperty("status").GetString().Should().Be("approved");
        (await fixture.Database.Scalar<int>(
            "SELECT attempts FROM marketplace.verification_notices WHERE user_id = @id", new Npgsql.NpgsqlParameter("id", person.UserId))).Should().Be(1);
        (await fixture.Database.Scalar<bool>(
            "SELECT sent_at IS NULL AND gave_up_at IS NULL FROM marketplace.verification_notices WHERE user_id = @id", new Npgsql.NpgsqlParameter("id", person.UserId)))
            .Should().BeTrue("ainda restam tentativas");
        Brevo.Status = HttpStatusCode.Created;
    }
}
