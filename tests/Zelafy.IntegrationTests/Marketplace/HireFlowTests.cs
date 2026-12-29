using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.ReconcileHires;
using Zelafy.Marketplace.Infrastructure.Hires;
using Zelafy.SharedKernel.Cqrs;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>Contratar, pagar e desfazer, de ponta a ponta pela API e sobre um PostgreSQL de verdade, com o pagamento de mentira.</summary>
public class HireFlowTests(IdentityApiFixture fixture) : ProposalFlow(fixture)
{
    private const string Jobs = $"{Panel}/jobs";

    private const string Cpf = "529.982.247-25";

    private const string Email = "quem.paga@exemplo.com";

    private async Task<(SignedIn Client, SignedIn Professional, Guid Order, Guid Proposal)> AnOffer()
    {
        var professional = await Verified();
        var (client, order) = await AskFor(timing: "flexible");
        var proposal = AProposal();
        (await Send(professional, order, proposal)).StatusCode.Should().Be(HttpStatusCode.OK);
        return (client, professional, order, (Guid)proposal["id"]!);
    }

    private static Dictionary<string, object?> APayment(Guid proposal, string method = "card") => new()
    {
        ["id"] = Guid.NewGuid(),
        ["proposalId"] = proposal,
        ["method"] = method,
        ["cpf"] = Cpf,
        ["email"] = Email,
        ["cardToken"] = method == "card" ? "tok_de_teste" : null,
    };

    private static Task<HttpResponseMessage> Pay(SignedIn client, Guid order, object payment)
        => client.Client.Post($"{Orders}/{order}/hires", payment, client.AccessToken);

    private static Task<HttpResponseMessage> Act(SignedIn person, string path, object? body = null)
        => person.Client.Post(path, body, person.AccessToken);

    private async Task Reconcile()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        foreach (var id in await scope.ServiceProvider.GetRequiredService<IHireRepository>().ListUnsettled(100, default))
        {
            await using var own = Fixture.Factory.Services.CreateAsyncScope();
            await own.ServiceProvider.GetRequiredService<ICommandDispatcher>().Dispatch(new ReconcileHireCommand(id));
        }
    }

    [Fact]
    public async Task ACard_Hires_AndEachSideSeesTheOther()
    {
        var (client, professional, order, proposal) = await AnOffer();
        var checkout = await Read(client, $"{Orders}/{order}/proposals/{proposal}/checkout");
        (checkout.GetProperty("available").GetBoolean(), checkout.GetProperty("simulated").GetBoolean()).Should().Be((true, true));
        checkout.GetRawText().Should().NotContain(professional.Phone.E164).And.NotContain("Maria Souza");
        (await Read(professional, Jobs)).GetArrayLength().Should().Be(0);

        var paying = await Pay(client, order, APayment(proposal));

        paying.StatusCode.Should().Be(HttpStatusCode.OK);
        paying.Headers.CacheControl!.NoStore.Should().BeTrue();
        var hire = await Json(paying);
        hire.GetProperty("status").GetString().Should().Be("paid");
        (hire.GetProperty("professional").GetString(), hire.GetProperty("phone").GetString()).Should().Be(("Maria Souza", professional.Phone.E164));
        var opened = await Read(client, $"{Orders}/{order}");
        opened.GetProperty("status").GetString().Should().Be("hired");
        opened.GetProperty("hire").GetProperty("phone").GetString().Should().Be(professional.Phone.E164);
        var line = (await Read(client, Orders)).EnumerateArray().Single();
        line.GetProperty("hired").GetProperty("professional").GetString().Should().Be("Maria S.");
        (await Read(client, $"{Orders}/{order}/proposals")).GetArrayLength().Should().Be(1);

        var id = hire.GetProperty("id").GetGuid();
        (await Read(professional, Jobs)).EnumerateArray().Single().GetProperty("id").GetGuid().Should().Be(id);
        var job = await Read(professional, $"{Jobs}/{id}");
        job.GetProperty("contact").GetProperty("phone").GetString().Should().Be(client.Phone.E164);
        job.GetProperty("contact").GetProperty("address").GetProperty("street").GetString().Should().Be("Rua de Teste");
        job.GetProperty("feeCents").GetInt32().Should().Be(2_100);
        var photo = await professional.Client.Get($"{Jobs}/{id}/photos/1", professional.AccessToken);
        photo.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        (await Read(professional, $"{Panel}/proposals")).GetArrayLength().Should().Be(0);

        var again = await Pay(client, order, APayment(proposal));
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(await Json(again)).Should().Be("marketplace.order.hired");
        await Dispatch();
        Fixture.Factory.Texts.TextsTo(professional.Phone.E164).Should().ContainSingle(text => text.StartsWith("Zelafy: voce foi contratado! Eletrica, Chuveiro,"));
    }

    [Fact]
    public async Task APix_WaitsForThePayment_AndTheRoutineFindsIt()
    {
        var (client, professional, order, proposal) = await AnOffer();

        var waiting = await Json(await Pay(client, order, APayment(proposal, "pix")));

        waiting.GetProperty("status").GetString().Should().Be("paying");
        waiting.GetProperty("pixCode").GetString().Should().StartWith("PIX-DE-TESTE");
        (await Read(client, Orders)).EnumerateArray().Single().GetProperty("status").GetString().Should().Be("paying");
        var refused = await Act(professional, $"{Panel}/proposals/{proposal}/withdrawal");
        Code(await Json(refused)).Should().Be("marketplace.proposal.being_paid");
        await Reconcile();
        (await Read(client, $"{Orders}/{order}")).GetProperty("status").GetString().Should().Be("paying");

        (await Act(client, $"{Orders}/{order}/hire/simulation", new { paid = true })).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Read(client, $"{Orders}/{order}")).GetProperty("status").GetString().Should().Be("hired");
        (await Read(professional, Jobs)).GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task APixNobodyPays_Ends_AndTheOrderIsStillOpen()
    {
        var (client, _, order, proposal) = await AnOffer();
        var id = (await Json(await Pay(client, order, APayment(proposal, "pix")))).GetProperty("id").GetGuid();
        await Fixture.Database.Execute($"UPDATE marketplace.hires SET created_at = created_at - interval '30 minutes' WHERE id = '{id}'");

        (await Read(client, $"{Orders}/{order}")).GetProperty("status").GetString().Should().Be("open");
        await Reconcile();

        (await Fixture.Database.Scalar<string>($"SELECT status::text FROM marketplace.hires WHERE id = '{id}' AND pix_code IS NULL")).Should().Be("Expired");
        (await Json(await Pay(client, order, APayment(proposal)))).GetProperty("status").GetString().Should().Be("paid");
    }

    [Fact]
    public async Task TheClientUndoes_AndTheMoneyGoesBack()
    {
        var (client, professional, order, proposal) = await AnOffer();
        var id = (await Json(await Pay(client, order, APayment(proposal)))).GetProperty("id").GetGuid();
        await Dispatch();

        (await Act(client, $"{Orders}/{order}/hire/cancellation")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Act(client, $"{Orders}/{order}/hire/cancellation")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var hire = (await Read(client, $"{Orders}/{order}")).GetProperty("hire");
        (hire.GetProperty("cancelledBy").GetString(), hire.GetProperty("refundedAt").ValueKind, hire.GetProperty("phone").ValueKind)
            .Should().Be(("client", JsonValueKind.Null, JsonValueKind.Null));
        await Reconcile();
        (await Read(client, $"{Orders}/{order}")).GetProperty("hire").GetProperty("refundedAt").ValueKind.Should().Be(JsonValueKind.String);

        var job = await Read(professional, $"{Jobs}/{id}");
        job.GetProperty("contact").ValueKind.Should().Be(JsonValueKind.Null);
        job.GetRawText().Should().NotContain("Rua de Teste").And.NotContain(client.Phone.E164);
        (await professional.Client.Get($"{Jobs}/{id}/photos/1", professional.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Fixture.Database.Scalar<long>($"SELECT count(*) FROM marketplace.order_photos WHERE order_id = '{order}'")).Should().Be(0);
        await Dispatch();
        Fixture.Factory.Texts.TextsTo(professional.Phone.E164).Should().ContainSingle(text => text.Contains("o cliente cancelou o servico"));
    }

    [Fact]
    public async Task WithinTheLastDay_TheClientIsToldToTalkToTheSupport()
    {
        var (client, _, order, proposal) = await AnOffer();
        await Pay(client, order, APayment(proposal));
        await Fixture.Database.Execute($"UPDATE marketplace.hires SET service_date = current_date WHERE order_id = '{order}'");

        var refused = await Act(client, $"{Orders}/{order}/hire/cancellation");

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(await Json(refused)).Should().Be("marketplace.hire.too_late");
    }

    [Fact]
    public async Task TheProfessionalLeaves_AndTheOrderIsQuotedAgain()
    {
        var (client, professional, order, proposal) = await AnOffer();
        var id = (await Json(await Pay(client, order, APayment(proposal)))).GetProperty("id").GetGuid();
        var other = await Verified();
        (await Send(other, order)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await Act(professional, $"{Jobs}/{id}/cancellation")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var opened = await Read(client, $"{Orders}/{order}");
        (opened.GetProperty("status").GetString(), opened.GetProperty("hire").GetProperty("cancelledBy").GetString()).Should().Be(("open", "professional"));
        await Reconcile();
        await Dispatch();
        Fixture.Factory.Texts.TextsTo(client.Phone.E164).Should().ContainSingle(text => text.Contains("nao podera fazer o servico"));
        var second = AProposal();
        (await Send(other, order, second)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(await Pay(client, order, APayment((Guid)second["id"]!)))).GetProperty("status").GetString().Should().Be("paid");
        (await Read(other, Jobs)).GetArrayLength().Should().Be(1);
        (await Read(professional, Jobs)).EnumerateArray().Single().GetProperty("status").GetString().Should().Be("cancelled");
    }

    [Fact]
    public async Task TheJobs_ComeByTheirDay_AndTheCancelledLast()
    {
        var professional = await Verified();
        var client = await MarketplaceSignIn.SignIn(Fixture.Factory);
        var hires = new List<Guid>();
        foreach (var days in new[] { 6, 2, 4, 5 })
        {
            var (_, order) = await AskFor(client, "flexible");
            var proposal = AProposal();
            proposal["date"] = DateTimeOffset.UtcNow.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            await Send(professional, order, proposal);
            hires.Add((await Json(await Pay(client, order, APayment((Guid)proposal["id"]!)))).GetProperty("id").GetGuid());
        }

        await Act(professional, $"{Jobs}/{hires[1]}/cancellation");
        await Act(professional, $"{Jobs}/{hires[3]}/cancellation");

        (await Read(professional, Jobs)).EnumerateArray().Select(job => job.GetProperty("id").GetGuid())
            .Should().Equal(hires[2], hires[0], hires[3], hires[1]);
    }

    [Fact]
    public async Task TwoPaymentsAtOnce_AreOneHire()
    {
        var (client, professional, order, proposal) = await AnOffer();
        var payment = APayment(proposal);
        var same = await Task.WhenAll(Pay(client, order, payment), Pay(client, order, payment));
        same.Should().OnlyContain(answer => answer.StatusCode == HttpStatusCode.OK);

        var (second, _, other, offer) = await AnOffer();
        var different = await Task.WhenAll(Pay(second, other, APayment(offer)), Pay(second, other, APayment(offer)));
        different.Should().Contain(answer => answer.StatusCode == HttpStatusCode.OK);

        (await Fixture.Database.Scalar<long>($"SELECT count(*) FROM marketplace.hires WHERE status = 'Paid' AND order_id IN ('{order}', '{other}')")).Should().Be(2);
        await Dispatch();
        Fixture.Factory.Texts.TextsTo(professional.Phone.E164).Count(text => text.Contains("foi contratado")).Should().Be(1);
    }

    [Fact]
    public async Task ThePaymentAndTheCancellationTogether_NeverLeaveAPaidHireOnACancelledOrder()
    {
        for (var round = 0; round < 5; round++)
        {
            var (client, professional, order, proposal) = await AnOffer();
            await Task.WhenAll(
                Pay(client, order, APayment(proposal)),
                Act(client, $"{Orders}/{order}/cancellation"),
                Act(professional, $"{Panel}/proposals/{proposal}/withdrawal"));

            (await Fixture.Database.Scalar<long>(
                "SELECT count(*) FROM marketplace.hires h JOIN marketplace.orders o ON o.id = h.order_id JOIN marketplace.proposals p ON p.id = h.proposal_id "
                + $"WHERE h.order_id = '{order}' AND h.status = 'Paid' AND (o.status <> 'Hired' OR p.status <> 'Hired')")).Should().Be(0);
        }
    }

    [Theory]
    [InlineData("cpf", "111.111.111-11", "cpf_invalid")]
    [InlineData("email", "sem-arroba", "email_invalid")]
    [InlineData("method", "boleto", "method_invalid")]
    [InlineData("cardToken", null, "method_invalid")]
    public async Task WhatIsWrong_IsRefusedWithItsReason(string field, string? value, string code)
    {
        var (client, _, order, proposal) = await AnOffer();
        var payment = APayment(proposal);
        payment[field] = value;

        var refused = await Pay(client, order, payment);

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(refused)).Should().Be($"marketplace.hire.{code}");
    }

    [Fact]
    public async Task NobodyElse_ReachesAHire()
    {
        var (client, professional, order, proposal) = await AnOffer();
        var id = (await Json(await Pay(client, order, APayment(proposal)))).GetProperty("id").GetGuid();
        var stranger = await Verified();
        var nobody = LoginClient.For(Fixture.Factory);

        foreach (var path in new[] { $"{Orders}/{order}/proposals/{proposal}/checkout", $"{Jobs}/{id}", $"{Jobs}/{id}/photos/1" })
        {
            (await stranger.Client.Get(path, stranger.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound, path);
            (await nobody.Get(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
        }

        foreach (var (path, body) in new (string, object?)[]
        {
            ($"{Orders}/{order}/hires", APayment(proposal)), ($"{Orders}/{order}/hire/cancellation", null),
            ($"{Orders}/{order}/hire/simulation", new { paid = true }), ($"{Jobs}/{id}/cancellation", null),
        })
        {
            (await Act(stranger, path, body)).StatusCode.Should().Be(HttpStatusCode.NotFound, path);
            (await nobody.Post(path, body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
        }

        (await client.Client.Get($"{Jobs}/{id}", client.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound, "nem o cliente entra pelo lado do profissional");
        (await Read(professional, $"{Jobs}/{id}")).GetProperty("summary").GetProperty("status").GetString().Should().Be("hired");
    }

    [Fact]
    public async Task WhoPays_IsNeverKept_NorLogged()
    {
        var (client, _, order, proposal) = await AnOffer();
        (await Pay(client, order, APayment(proposal))).StatusCode.Should().Be(HttpStatusCode.OK);

        var saved = await Fixture.Database.Scalar<string>($"SELECT string_agg(h::text, '|') FROM marketplace.hires h WHERE order_id = '{order}'");
        saved.Should().NotBeEmpty().And.NotContain("52998224725").And.NotContain("exemplo.com").And.NotContain("tok_de_teste");
        string.Join('\n', Fixture.Factory.Logs.Events.Select(LogEventExtensions.Json))
            .Should().NotContain("52998224725").And.NotContain(Cpf).And.NotContain(Email).And.NotContain("tok_de_teste");
    }

    [Fact]
    public void TheRoutine_RunsWithTheApi()
        => Fixture.Factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().Should().ContainSingle(service => service is HireWorker);
}
