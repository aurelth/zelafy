using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>A proposta do profissional e a comparação do cliente, de ponta a ponta pela API e sobre um PostgreSQL de verdade.</summary>
public class ProposalFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string Panel = "/api/marketplace/professional";
    private const string Orders = OrderTestKit.Root;

    /// <summary>Um profissional que faz o Chuveiro em Blumenau; aprovado por SQL, que é o que a equipe faz pelo painel.</summary>
    private async Task<SignedIn> Hire(string status = "Approved", string service = OrderTestKit.Service, string city = "blumenau")
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        (await person.Client.SaveProfessionalProfile(person.AccessToken, new { services = new[] { service }, cities = new[] { city }, about = "Eletricista." }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        await fixture.Database.Execute($"UPDATE marketplace.professional_profiles SET status = '{status}' WHERE user_id = '{person.UserId}'");
        return person;
    }

    private async Task<(SignedIn Client, Guid Order)> AskFor(SignedIn? client = null, string timing = "date")
    {
        var person = client ?? await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);
        order["timing"] = timing;
        (await person.Client.SubmitOrder(person.AccessToken, order, OrderTestKit.Photo())).StatusCode.Should().Be(HttpStatusCode.OK);
        return (person, (Guid)order["id"]!);
    }

    private static Dictionary<string, object?> AProposal() => new()
    {
        ["id"] = Guid.NewGuid(),
        ["priceCents"] = 21_000,
        ["includesMaterial"] = true,
        ["details"] = "Chuveiro novo, troca e teste.",
        ["date"] = DateTimeOffset.UtcNow.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        ["period"] = "morning",
    };

    private static Task<HttpResponseMessage> Send(SignedIn professional, Guid order, object? proposal = null)
        => professional.Client.Post($"{Panel}/orders/{order}/proposals", proposal ?? AProposal(), professional.AccessToken);

    private static async Task<JsonElement> Read(SignedIn person, string path)
    {
        var response = await person.Client.Get(path, person.AccessToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK, path);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        return await Json(response);
    }

    private async Task Dispatch()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        while (await scope.ServiceProvider.GetRequiredService<INoticeDispatcher>().DispatchDue(default) > 0)
        {
        }
    }

    private int NewOrderTexts(SignedIn person)
        => fixture.Factory.Texts.TextsTo(person.Phone.E164).Count(text => text == "Zelafy: novo pedido em Blumenau: Eletrica, Chuveiro. Abra zelafy.com para enviar sua proposta.");

    private static bool Has(JsonElement list, Guid order, string id = "id") => list.EnumerateArray().Any(line => line.GetProperty(id).GetGuid() == order);

    [Fact]
    public async Task AnOrder_IsSeen_Quoted_Compared_AndTheProposalWithdrawn()
    {
        var professional = await Hire();
        var (client, order) = await AskFor();

        var line = (await Read(professional, $"{Panel}/orders")).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == order);
        line.GetProperty("photos").GetInt32().Should().Be(1);
        var opened = await Read(professional, $"{Panel}/orders/{order}");
        opened.GetProperty("client").GetString().Should().Be("Maria S.");
        opened.GetProperty("proposal").ValueKind.Should().Be(JsonValueKind.Null);
        (line.GetRawText() + opened.GetRawText()).Should().NotContain("Rua de Teste").And.NotContain("Apto 302").And.NotContain("89010");
        var photo = await professional.Client.Get($"{Panel}/orders/{order}/photos/1", professional.AccessToken);
        photo.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        photo.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");

        var proposal = AProposal();
        var sent = await Json(await Send(professional, order, proposal));
        sent.GetProperty("status").GetString().Should().Be("sent");
        var id = sent.GetProperty("id").GetGuid();
        id.Should().Be((Guid)proposal["id"]!);

        Has(await Read(professional, $"{Panel}/orders"), order).Should().BeFalse();
        var mine = (await Read(professional, $"{Panel}/proposals")).EnumerateArray().Should().ContainSingle().Subject;
        mine.GetProperty("orderId").GetGuid().Should().Be(order);
        mine.GetProperty("proposal").GetProperty("priceCents").GetInt32().Should().Be(21_000);

        (await Read(client, Orders)).EnumerateArray().Single().GetProperty("proposals").GetInt32().Should().Be(1);
        var offer = (await Read(client, $"{Orders}/{order}/proposals")).EnumerateArray().Should().ContainSingle().Subject;
        offer.GetProperty("professional").GetString().Should().Be("Maria S.");
        offer.GetProperty("hasPhoto").GetBoolean().Should().BeFalse();
        var profile = await Read(client, $"{Orders}/{order}/proposals/{id}");
        profile.GetProperty("services").EnumerateArray().Select(code => code.GetString()).Should().Equal(OrderTestKit.Service);
        profile.GetRawText().Should().NotContain(professional.UserId.ToString()).And.NotContain("9****");
        (await client.Client.Get($"{Orders}/{order}/proposals/{id}/photo", client.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound, "não tem foto");

        (await professional.Client.Post($"{Panel}/proposals/{id}/withdrawal", null, professional.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Read(client, $"{Orders}/{order}/proposals")).GetArrayLength().Should().Be(0);
        (await Read(client, Orders)).EnumerateArray().Single().GetProperty("proposals").GetInt32().Should().Be(0);
        Has(await Read(professional, $"{Panel}/orders"), order).Should().BeTrue();
        (await Send(professional, order)).StatusCode.Should().Be(HttpStatusCode.OK, "retirada uma, cabe outra");
    }

    [Fact]
    public async Task ThePhotoOfTheProfessional_OpensOnlyForTheClientOfTheOrder()
    {
        var professional = await Hire();
        (await professional.Client.UploadPhoto(professional.AccessToken, JpegFile.Square())).StatusCode.Should().Be(HttpStatusCode.OK);
        var (client, order) = await AskFor();
        var id = (await Json(await Send(professional, order))).GetProperty("id").GetGuid();
        var path = $"{Orders}/{order}/proposals/{id}/photo";

        (await Read(client, $"{Orders}/{order}/proposals"))[0].GetProperty("hasPhoto").GetBoolean().Should().BeTrue();
        var photo = await client.Client.Get(path, client.AccessToken);
        photo.StatusCode.Should().Be(HttpStatusCode.OK);
        photo.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");

        var stranger = await MarketplaceSignIn.SignIn(fixture.Factory);
        (await stranger.Client.Get(path, stranger.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.Get($"{Orders}/{order}/proposals/{id}", stranger.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.Get($"{Orders}/{order}/proposals", stranger.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OnlyWhoIsVerifiedAndServesTheOrder_ReachesIt_AndNobodyGetsInWithoutALogin()
    {
        var (client, order) = await AskFor();
        var waiting = await Hire("InReview");
        var elsewhere = await Hire(city: "joinville");
        var cleaner = await Hire(service: "cleaning-home");

        Code(await Json(await waiting.Client.Get($"{Panel}/orders", waiting.AccessToken))).Should().Be("marketplace.professional.not_verified");
        (await Send(waiting, order)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.Client.Get($"{Panel}/orders", client.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        foreach (var other in new[] { elsewhere, cleaner })
        {
            Has(await Read(other, $"{Panel}/orders"), order).Should().BeFalse();
            (await other.Client.Get($"{Panel}/orders/{order}", other.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await other.Client.Get($"{Panel}/orders/{order}/photos/1", other.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await Send(other, order)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var nobody = LoginClient.For(fixture.Factory);
        foreach (var path in new[]
        {
            $"{Panel}/orders", $"{Panel}/orders/{order}", $"{Panel}/orders/{order}/photos/1", $"{Panel}/proposals",
            $"{Orders}/{order}/proposals", $"{Orders}/{order}/proposals/{order}", $"{Orders}/{order}/proposals/{order}/photo",
        })
        {
            (await nobody.Get(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
        }

        (await nobody.Post($"{Panel}/orders/{order}/proposals", AProposal())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await nobody.Post($"{Panel}/proposals/{order}/withdrawal", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("priceCents", 999, "marketplace.proposal.price_invalid")]
    [InlineData("includesMaterial", null, "marketplace.proposal.material_invalid")]
    [InlineData("details", "curta", "marketplace.proposal.details_invalid")]
    [InlineData("details", "Me chama no 47 90000-0000", "marketplace.proposal.contact")]
    [InlineData("date", "2020-01-01", "marketplace.proposal.schedule_invalid")]
    public async Task WhatIsWrong_IsRefusedWithItsReason(string field, object? value, string code)
    {
        var professional = await Hire();
        var (_, order) = await AskFor();
        var proposal = AProposal();
        proposal[field] = value;

        var response = await Send(professional, order, proposal);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(response)).Should().Be(code);
    }

    [Fact]
    public async Task TheSameProposalTwiceAtOnce_IsOne_AndTwoDifferentOnesAreOneToo()
    {
        var professional = await Hire();
        var (_, order) = await AskFor();
        var proposal = AProposal();

        var same = await Task.WhenAll(Send(professional, order, proposal), Send(professional, order, proposal));
        same.Should().OnlyContain(answer => answer.StatusCode == HttpStatusCode.OK);

        var (_, second) = await AskFor();
        var different = await Task.WhenAll(Send(professional, second), Send(professional, second));
        different.Select(answer => answer.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await fixture.Database.Scalar<long>($"SELECT count(*) FROM marketplace.proposals WHERE order_id IN ('{order}', '{second}')")).Should().Be(2);
    }

    [Fact]
    public async Task ACancelledOrder_IsClosed_AndAnOldOneLeavesThePanel()
    {
        var quoted = await Hire();
        var late = await Hire();
        var (client, order) = await AskFor();
        await Send(quoted, order);
        var (_, old) = await AskFor(client, "soon");
        var (_, past) = await AskFor(client);
        var (_, recent) = await AskFor(client, "flexible");
        await fixture.Database.Execute($"UPDATE marketplace.orders SET created_at = now() - interval '31 days' WHERE id = '{old}'");
        await fixture.Database.Execute($"UPDATE marketplace.orders SET wanted_date = current_date - 2 WHERE id = '{past}'");
        await client.Client.Post($"{Orders}/{order}/cancellation", null, client.AccessToken);

        var panel = await Read(late, $"{Panel}/orders");
        new[] { order, old, past, recent }.Select(id => Has(panel, id)).Should().Equal(false, false, false, true);
        foreach (var id in new[] { order, old, past })
        {
            var refused = await Send(late, id);
            refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
            Code(await Json(refused)).Should().Be("marketplace.proposal.order_closed");
        }

        (await Read(quoted, $"{Panel}/orders/{order}")).GetProperty("proposal").GetProperty("status").GetString().Should().Be("order-cancelled");
        (await Read(client, $"{Orders}/{order}/proposals")).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task TheTexts_TellUpToThreeNewOrdersADay_AndOnlyTheFirstProposal()
    {
        await Dispatch();
        var professional = await Hire();
        var own = await Hire();
        var elsewhere = await Hire(city: "joinville");
        var waiting = await Hire("InReview");
        var client = await MarketplaceSignIn.SignIn(fixture.Factory);

        var orders = new List<Guid> { (await AskFor(client)).Order };
        await AskFor(own);
        await Dispatch();
        NewOrderTexts(professional).Should().Be(2);
        NewOrderTexts(own).Should().Be(1, "ninguém é avisado do próprio pedido");
        orders.Add((await AskFor(client)).Order);
        orders.Add((await AskFor(client)).Order);
        await Dispatch();

        NewOrderTexts(professional).Should().Be(3, "houve quatro pedidos");
        NewOrderTexts(own).Should().Be(3);
        (NewOrderTexts(elsewhere), NewOrderTexts(waiting)).Should().Be((0, 0));

        // No dia seguinte o limite recomeça.
        await fixture.Database.Execute($"UPDATE marketplace.notices SET created_at = created_at - interval '1 day' WHERE user_id = '{professional.UserId}'");
        await AskFor(client);
        await Dispatch();
        NewOrderTexts(professional).Should().Be(4);
        NewOrderTexts(own).Should().Be(3);

        const string First = "Zelafy: seu pedido de Eletrica recebeu a primeira proposta. Abra zelafy.com para comparar.";
        await Send(professional, orders[0]);
        await Send(own, orders[0]);
        await Dispatch();
        fixture.Factory.Texts.TextsTo(client.Phone.E164).Where(text => text == First).Should().ContainSingle();
    }

    [Fact]
    public async Task WhatAProposalSays_NeverReachesTheLogs()
    {
        var professional = await Hire();
        var (_, order) = await AskFor();
        var proposal = AProposal();
        proposal["details"] = "Texto secreto da proposta";
        (await Send(professional, order, proposal)).StatusCode.Should().Be(HttpStatusCode.OK);

        string.Join('\n', fixture.Factory.Logs.Events.Select(LogEventExtensions.Json))
            .Should().NotBeEmpty().And.NotContain("Texto secreto").And.NotContain("Rua de Teste");
    }
}
