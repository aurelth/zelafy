namespace Zelafy.Identity.Application;

/// <summary>Os dois tokens de uma sessão, como o cliente os recebe.</summary>
public sealed record SessionTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

/// <summary>
/// A sessão aberta por um login confirmado. <paramref name="IsNewUser"/> é verdade no primeiro login do celular;
/// <paramref name="ProfileComplete"/> diz se o cadastro está concluído (quem entrou e abandonou o cadastro volta a
/// ele no login seguinte, mesmo não sendo mais um usuário novo).
/// </summary>
public sealed record Session(Guid UserId, bool IsNewUser, bool ProfileComplete, SessionTokens Tokens);
