using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Application.Notices;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>O que os testes de propostas e de contratação fazem igual: um profissional verificado, um pedido e uma proposta.</summary>
public abstract class ProposalFlow(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    /// <summary>A API e o banco que os testes da classe dividem.</summary>
    private protected IdentityApiFixture Fixture { get; } = fixture;

    private protected const string Panel = "/api/marketplace/professional";
    private protected const string Orders = OrderTestKit.Root;

    /// <summary>Um profissional que faz o Chuveiro em Blumenau; aprovado por SQL, que é o que a equipe faz pelo painel.</summary>
    private protected async Task<SignedIn> Verified(string status = "Approved", string service = OrderTestKit.Service, string city = "blumenau")
    {
        var person = await MarketplaceSignIn.SignIn(Fixture.Factory);
        (await person.Client.SaveProfessionalProfile(person.AccessToken, new { services = new[] { service }, cities = new[] { city }, about = "Eletricista." }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        await Fixture.Database.Execute($"UPDATE marketplace.professional_profiles SET status = '{status}' WHERE user_id = '{person.UserId}'");
        return person;
    }

    private protected async Task<(SignedIn Client, Guid Order)> AskFor(SignedIn? client = null, string timing = "date")
    {
        var person = client ?? await MarketplaceSignIn.SignIn(Fixture.Factory);
        var order = await OrderTestKit.AnOrder(person.Client);
        order["timing"] = timing;
        (await person.Client.SubmitOrder(person.AccessToken, order, OrderTestKit.Photo())).StatusCode.Should().Be(HttpStatusCode.OK);
        return (person, (Guid)order["id"]!);
    }

    private protected static Dictionary<string, object?> AProposal() => new()
    {
        ["id"] = Guid.NewGuid(),
        ["priceCents"] = 21_000,
        ["includesMaterial"] = true,
        ["details"] = "Chuveiro novo, troca e teste.",
        ["date"] = DateTimeOffset.UtcNow.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        ["period"] = "morning",
    };

    private protected static Task<HttpResponseMessage> Send(SignedIn professional, Guid order, object? proposal = null)
        => professional.Client.Post($"{Panel}/orders/{order}/proposals", proposal ?? AProposal(), professional.AccessToken);

    private protected static async Task<JsonElement> Read(SignedIn person, string path)
    {
        var response = await person.Client.Get(path, person.AccessToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK, path);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        return await Json(response);
    }

    private protected async Task Dispatch()
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        while (await scope.ServiceProvider.GetRequiredService<INoticeDispatcher>().DispatchDue(default) > 0)
        {
        }
    }

    private protected static bool Has(JsonElement list, Guid order, string id = "id") => list.EnumerateArray().Any(line => line.GetProperty(id).GetGuid() == order);
}
