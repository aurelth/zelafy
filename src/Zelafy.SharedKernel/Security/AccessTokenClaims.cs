namespace Zelafy.SharedKernel.Security;

/// <summary>
/// Os nomes das claims do token de acesso que mais de uma parte precisa conhecer: quem emite (Identity) e quem valida
/// (a API). Um nome só, escrito num lugar só.
/// </summary>
public static class AccessTokenClaims
{
    /// <summary>Uma claim por papel da pessoa ("client", "professional", "admin"). Quem ainda não concluiu o cadastro não tem nenhuma.</summary>
    public const string Role = "role";
}
