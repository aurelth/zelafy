using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.IntegrationTests.Admin;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Storage;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>O que os testes do pedido repetem: as perguntas de verdade do Chuveiro respondidas e o resto preenchido.</summary>
internal static class OrderTestKit
{
    public const string Root = "/api/marketplace/orders";
    public const string Service = "electrical-shower";

    public static async Task<Dictionary<string, object?>> AnOrder(LoginClient client, string service = Service)
    {
        var questions = await Json(await client.Get($"/api/marketplace/questions?service={service}"));
        var answers = questions.GetProperty("own").EnumerateArray().Concat(questions.GetProperty("common").EnumerateArray())
            .Where(question => question.GetProperty("required").GetBoolean())
            .Select(question => (object)new
            {
                questionId = question.GetProperty("id").GetGuid(),
                values = new[]
                {
                    question.GetProperty("kind").GetString() switch
                    {
                        "number" => "2",
                        "text" => "Um texto curto",
                        _ => question.GetProperty("options")[0].GetString(),
                    },
                },
            }).ToArray();
        return new Dictionary<string, object?>
        {
            ["id"] = Guid.NewGuid(),
            ["service"] = service,
            ["answers"] = answers,
            ["postalCode"] = "89010-100",
            ["number"] = "120",
            ["complement"] = "Apto 302",
            ["description"] = "O chuveiro parou de esquentar.",
            ["timing"] = "date",
            ["date"] = DateTimeOffset.UtcNow.AddDays(5).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            ["period"] = "morning",
        };
    }

    public static byte[] Photo(int width = 1600, int height = 1200) => new JpegFile().Tables().Frame(width, height).Scan().End();
}

/// <summary>O pedido do cliente, de ponta a ponta pela API e sobre um PostgreSQL de verdade.</summary>
public class OrderFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string Root = OrderTestKit.Root;

    private InMemoryFileStorage Storage => fixture.Factory.Services.GetRequiredService<InMemoryFileStorage>();

    private async Task<string[]> KeysOf(Guid orderId)
        => await fixture.Database.Scalar<string[]>($"SELECT coalesce(array_agg(storage_key::text ORDER BY position), ARRAY[]::text[]) FROM marketplace.order_photos WHERE order_id = '{orderId}'") ?? [];

    private Task<long> OrdersOf(Guid userId) => fixture.Database.Scalar<long>($"SELECT count(*) FROM marketplace.orders WHERE client_id = '{userId}'");

    [Fact]
    public async Task AnOrder_IsSent_Listed_Opened_AndCancelled_WithItsPhotos()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);
        var secret = "GPS -26.9194";

        var sending = await person.Client.SubmitOrder(person.AccessToken, order, OrderTestKit.Photo(), JpegFile.SquareWithMetadata(secret, 900));

        sending.StatusCode.Should().Be(HttpStatusCode.OK);
        var sent = await Json(sending);
        var id = sent.GetProperty("id").GetGuid();
        id.Should().Be((Guid)order["id"]!);
        sent.GetProperty("status").GetString().Should().Be("open");
        sent.GetProperty("service").GetProperty("category").GetString().Should().Be("Elétrica");
        sent.GetProperty("address").GetProperty("street").GetString().Should().Be("Rua de Teste");
        sent.GetProperty("schedule").GetProperty("date").GetString().Should().Be((string)order["date"]!);
        sent.GetProperty("photos").GetInt32().Should().Be(2);

        var list = await Json(await person.Client.Get(Root, person.AccessToken));
        list.EnumerateArray().Should().ContainSingle().Which.GetProperty("neighborhood").GetString().Should().Be("Centro");
        var opened = await Json(await person.Client.Get($"{Root}/{id}", person.AccessToken));
        // A data volta do banco em microssegundos: o resto é igual, letra por letra.
        opened.GetProperty("answers").GetRawText().Should().Be(sent.GetProperty("answers").GetRawText());
        opened.GetProperty("address").GetRawText().Should().Be(sent.GetProperty("address").GetRawText());
        opened.GetProperty("schedule").GetRawText().Should().Be(sent.GetProperty("schedule").GetRawText());

        var photo = await person.Client.Get($"{Root}/{id}/photos/2", person.AccessToken);
        photo.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        photo.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        photo.Headers.CacheControl!.NoStore.Should().BeTrue();
        Encoding.ASCII.GetString(await photo.Content.ReadAsByteArrayAsync()).Should().NotContain(secret);

        var keys = await KeysOf(id);
        keys.Should().HaveCount(2).And.OnlyContain(key => key.StartsWith("orders/", StringComparison.Ordinal) && Storage.Read(key) != null);

        var cancelled = await Json(await person.Client.Post($"{Root}/{id}/cancellation", null, person.AccessToken));
        cancelled.GetProperty("status").GetString().Should().Be("cancelled");
        cancelled.GetProperty("photos").GetInt32().Should().Be(0);
        (await KeysOf(id)).Should().BeEmpty();
        keys.Should().OnlyContain(key => Storage.Read(key) == null, "cancelar apaga as fotos na hora");
        (await person.Client.Get($"{Root}/{id}/photos/1", person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await person.Client.Post($"{Root}/{id}/cancellation", null, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK, "repetir não muda nada");
    }

    [Fact]
    public async Task TheSameOrderSentTwiceAtOnce_IsOneOrder_AndKeepsNoSpareFile()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);

        var answers = await Task.WhenAll(
            person.Client.SubmitOrder(person.AccessToken, order, OrderTestKit.Photo()),
            person.Client.SubmitOrder(person.AccessToken, order, OrderTestKit.Photo()));

        answers.Should().OnlyContain(answer => answer.StatusCode == HttpStatusCode.OK);
        (await OrdersOf(person.UserId)).Should().Be(1);
        (await KeysOf((Guid)order["id"]!)).Should().ContainSingle();
    }

    [Fact]
    public async Task TheOrderOfAnotherPerson_AnswersAsIfItDidNotExist_AndNobodyGetsInWithoutALogin()
    {
        var owner = await MarketplaceSignIn.SignIn(fixture.Factory);
        var stranger = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(owner.Client);
        var id = order["id"];
        (await owner.Client.SubmitOrder(owner.AccessToken, order, OrderTestKit.Photo())).StatusCode.Should().Be(HttpStatusCode.OK);

        foreach (var response in new[]
        {
            await stranger.Client.Get($"{Root}/{id}", stranger.AccessToken),
            await stranger.Client.Get($"{Root}/{id}/photos/1", stranger.AccessToken),
            await stranger.Client.Post($"{Root}/{id}/cancellation", null, stranger.AccessToken),
            await stranger.Client.SubmitOrder(stranger.AccessToken, order),
        })
        {
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            Code(await Json(response)).Should().Be("marketplace.order.not_found");
        }

        (await Json(await stranger.Client.Get(Root, stranger.AccessToken))).GetArrayLength().Should().Be(0);
        var nobody = LoginClient.For(fixture.Factory);
        (await nobody.Get(Root)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await nobody.Get($"{Root}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await nobody.SubmitOrder(null, order)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Json(await owner.Client.Get($"{Root}/{id}", owner.AccessToken))).GetProperty("status").GetString().Should().Be("open");
    }

    [Theory]
    [InlineData("postalCode", "89801-000", HttpStatusCode.Conflict, "marketplace.order.city_not_served")]
    [InlineData("postalCode", "99999999", HttpStatusCode.NotFound, "marketplace.postal_code.not_found")]
    [InlineData("postalCode", "88220000", HttpStatusCode.BadRequest, "marketplace.order.address_invalid")]
    [InlineData("service", "nao-existe", HttpStatusCode.Conflict, "marketplace.order.service_unavailable")]
    [InlineData("answers", null, HttpStatusCode.BadRequest, "marketplace.order.answers_invalid")]
    [InlineData("description", "curta", HttpStatusCode.BadRequest, "marketplace.order.description_invalid")]
    [InlineData("date", "2020-01-01", HttpStatusCode.BadRequest, "marketplace.order.schedule_invalid")]
    [InlineData("date", "amanhã", HttpStatusCode.BadRequest, "marketplace.order.answers_invalid")]
    public async Task WhatIsWrong_IsRefusedWithItsReason(string field, string? value, HttpStatusCode status, string code)
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);
        order[field] = value;

        var response = await person.Client.SubmitOrder(person.AccessToken, order, OrderTestKit.Photo());

        response.StatusCode.Should().Be(status);
        Code(await Json(response)).Should().Be(code);
        (await OrdersOf(person.UserId)).Should().Be(0);
    }

    [Fact]
    public async Task WhatIsNotAnOrderAtAll_IsRefused_AndAFileThatIsNotAPhotoToo()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);

        Code(await Json(await person.Client.Post(Root, new { }, person.AccessToken))).Should().Be("marketplace.order.answers_invalid");
        Code(await Json(await person.Client.SubmitOrder(person.AccessToken, order, Photos.Png()))).Should().Be("marketplace.order.photos_invalid");
        (await person.Client.SubmitOrder(person.AccessToken, order, new byte[17 * 1024 * 1024])).StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task APostalCodeOfAWholeCity_KeepsTheTypedStreet()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);
        (order["postalCode"], order["street"], order["neighborhood"]) = ("88220-000", "Rua 240", "Meia Praia");

        var sent = await Json(await person.Client.SubmitOrder(person.AccessToken, order));

        sent.GetProperty("address").GetProperty("street").GetString().Should().Be("Rua 240");
        sent.GetProperty("address").GetProperty("city").GetString().Should().Be("Itapema");
    }

    [Fact]
    public async Task ThereAreTenOpenOrdersAtMost_EvenIfTheLastTwoComeTogether()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        for (var i = 0; i < 9; i++)
        {
            (await person.Client.SubmitOrder(person.AccessToken, await OrderTestKit.AnOrder(person.Client))).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var last = await OrderTestKit.AnOrder(person.Client);
        var extra = await OrderTestKit.AnOrder(person.Client);
        var answers = await Task.WhenAll(person.Client.SubmitOrder(person.AccessToken, last), person.Client.SubmitOrder(person.AccessToken, extra));

        answers.Select(answer => answer.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await OrdersOf(person.UserId)).Should().Be(10);
    }

    [Fact]
    public async Task TheAddressAndTheDescription_NeverReachTheLogs()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);
        (order["complement"], order["description"]) = ("Bloco Secreto", "Descricao que ninguem pode ler no log");
        await person.Client.SubmitOrder(person.AccessToken, order);

        var logs = string.Join('\n', fixture.Factory.Logs.Events.Select(LogEventExtensions.Json));
        logs.Should().NotBeEmpty().And.NotContain("Bloco Secreto").And.NotContain("ninguem pode ler").And.NotContain("Rua de Teste");
    }

    [Fact]
    public async Task TheQuestionsOfAService_AreOpenToAnyone()
    {
        var response = await LoginClient.For(fixture.Factory).Get($"/api/marketplace/questions?service={OrderTestKit.Service}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var questions = await Json(response);
        questions.GetProperty("own").GetArrayLength().Should().BeGreaterThan(0);
        questions.GetProperty("common")[0].GetProperty("text").GetString().Should().Be("Como é o imóvel?");
        (await LoginClient.For(fixture.Factory).Get("/api/marketplace/questions?service=nao-existe")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var onlyCommon = await Json(await LoginClient.For(fixture.Factory).Get("/api/marketplace/questions"));
        onlyCommon.GetProperty("own").GetArrayLength().Should().Be(0);
        onlyCommon.GetProperty("common").GetArrayLength().Should().Be(1);
    }
}

/// <summary>A cidade ligada no painel e o SMS a quem esperava por ela, uma vez só.</summary>
public class CityOpeningFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string Cities = "/api/admin/catalog/cities";

    private async Task Dispatch()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<INoticeDispatcher>().DispatchDue(default);
    }

    private static JsonElement Chapeco(JsonElement catalog)
        => catalog.GetProperty("cities").EnumerateArray().Single(city => city.GetProperty("name").GetString() == "Chapecó");

    [Fact]
    public async Task TurningACityOn_TextsWhoWaited_Once_AndThePanelSaysHowManyWereWaiting()
    {
        var first = await MarketplaceSignIn.SignIn(fixture.Factory);
        var second = await MarketplaceSignIn.SignIn(fixture.Factory);
        foreach (var person in new[] { first, second })
        {
            (await person.Client.Put("/api/marketplace/waiting-list/4204202", new { }, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var admin = await MarketplaceSignIn.SignIn(fixture.Factory);
        var token = await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId);
        var added = Chapeco(await Json(await admin.Client.Post(Cities, new { ibgeCode = 4204202 }, token)));
        added.GetProperty("waiting").GetInt32().Should().Be(2);
        var text = added.GetProperty("openingText").GetString()!;
        await Dispatch();
        fixture.Factory.Texts.TextsTo(first.Phone.E164).Should().NotContain(text, "a cidade ainda está desligada");

        var on = Chapeco(await Json(await admin.Client.Put($"{Cities}/{added.GetProperty("code").GetString()}/active", new { active = true }, token)));
        on.GetProperty("active").GetBoolean().Should().BeTrue();
        await Dispatch();
        await Dispatch();

        foreach (var person in new[] { first, second })
        {
            fixture.Factory.Texts.TextsTo(person.Phone.E164).Where(sent => sent == text).Should().ContainSingle();
        }

        (await fixture.Database.Scalar<long>("SELECT count(*) FROM marketplace.waiting_list WHERE ibge_code = 4204202")).Should().Be(0);
        Chapeco(await Json(await admin.Client.Get("/api/admin/catalog", token))).GetProperty("waiting").GetInt32().Should().Be(0);
    }
}

/// <summary>A API com o envio de pedidos limitado a 2 por endereço.</summary>
public sealed class OrderSubmitLimitFixture : IdentityApiFixture
{
    protected override IReadOnlyDictionary<string, string?>? Settings { get; } = new Dictionary<string, string?>
    {
        ["RateLimiting:OrderSubmit:PermitLimit"] = "2",
        ["RateLimiting:OrderSubmit:Window"] = "01:00:00",
    };
}

public class OrderSubmitLimitTests(OrderSubmitLimitFixture fixture) : IClassFixture<OrderSubmitLimitFixture>
{
    [Fact]
    public async Task OnlyTheSendingIsLimited()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        for (var i = 0; i < 2; i++)
        {
            (await person.Client.SubmitOrder(person.AccessToken, await OrderTestKit.AnOrder(person.Client))).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        (await person.Client.SubmitOrder(person.AccessToken, await OrderTestKit.AnOrder(person.Client))).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await person.Client.Get(OrderTestKit.Root, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
