using System.Net;
using Microsoft.IdentityModel.JsonWebTokens;
using Zelafy.IntegrationTests.Identity;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>Quem entrou: o "navegador", o celular, o token de acesso e o id do usuário.</summary>
internal sealed record SignedIn(LoginClient Client, (string Formatted, string E164) Phone, string AccessToken, Guid UserId);

internal static class MarketplaceSignIn
{
    /// <summary>Entra com um celular novo; quem pede conclui o cadastro (como cliente, por padrão) ou fica sem concluí-lo.</summary>
    public static async Task<SignedIn> SignIn(IdentityApiFactory factory, string? startingRole = "client")
    {
        var phone = TestPhones.New();
        var client = LoginClient.For(factory);
        var token = await client.LogIn(factory, phone);
        var userId = Guid.Parse(new JsonWebToken(token).Subject);

        if (startingRole is not null)
        {
            var completed = await client.Profile(token, new { name = "Maria Souza", role = startingRole, acceptedTerms = true });
            completed.StatusCode.Should().Be(HttpStatusCode.OK);
            token = (await ApiJson.Json(completed)).GetProperty("accessToken").GetString()!;
        }

        return new SignedIn(client, phone, token, userId);
    }
}
