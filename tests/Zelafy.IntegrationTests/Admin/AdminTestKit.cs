using System.Net;
using Zelafy.IntegrationTests.Identity;
using Zelafy.TestSupport;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Admin;

/// <summary>O que os testes do painel do Admin repetem: dar o papel de Admin e mandar um cadastro para análise.</summary>
internal static class AdminTestKit
{
    public static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    /// <summary>
    /// Dá o papel de Admin a quem já entrou, por SQL (como será em produção: não há rota para isto), e devolve o token novo:
    /// o papel só aparece no token da próxima renovação da sessão.
    /// </summary>
    public static async Task<string> GrantAdmin(TestDatabase database, LoginClient client, Guid userId)
    {
        await database.Execute($"UPDATE identity.users SET roles = array_append(roles, 'Admin') WHERE id = '{userId}'");
        var refreshed = await client.Refresh();
        refreshed.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await Json(refreshed)).GetProperty("accessToken").GetString()!;
    }

    /// <summary>O passo 1 do perfil de profissional, os quatro documentos e o envio para análise, como a pessoa faria.</summary>
    public static async Task SendForReview(LoginClient client, string token, byte[]? idFront = null)
    {
        (await client.SaveProfessionalProfile(token, new { services = new[] { "cleaning-home" }, cities = new[] { "blumenau" }, about = "" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        foreach (var type in AllFour)
        {
            var bytes = type == "id-front" ? idFront ?? Photos.Jpeg() : Photos.Jpeg();
            (await client.UploadDocument(token, type, bytes)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        (await client.SubmitVerification(token)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
