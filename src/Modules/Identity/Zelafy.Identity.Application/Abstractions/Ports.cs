using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Identity.Application.Abstractions;

// Os repositórios gravam na hora (sem "salvar depois"): a transação do comando, aberta pelo pipeline, é que
// confirma ou desfaz tudo junto.
public interface ILoginChallengeRepository
{
    /// <summary>
    /// O desafio mais recente do celular, ou nulo se nunca pediu código. Dentro de uma transação, também trava o
    /// celular até o fim dela: pedidos e tentativas simultâneos do mesmo número passam um de cada vez, e é isso que
    /// faz o limite de tentativas valer.
    /// </summary>
    Task<LoginChallenge?> FindLatest(PhoneNumber phone, CancellationToken cancellationToken);

    /// <summary>Os instantes em que o celular pediu código depois de <paramref name="since"/> (o limite não conta), do mais antigo ao mais novo.</summary>
    Task<IReadOnlyList<DateTimeOffset>> CreatedSince(PhoneNumber phone, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>
    /// Os instantes dos desafios (um por SMS enviado) de TODOS os celulares depois de <paramref name="since"/> (o limite
    /// não conta), no máximo <paramref name="limit"/>, do mais novo ao mais antigo. É daqui que sai o teto global de SMS.
    /// </summary>
    Task<IReadOnlyList<DateTimeOffset>> NewestCreatedSince(DateTimeOffset since, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Pega a trava global de envio até o fim da transação: quem a tem é o único que confere o teto e envia, e é isso
    /// que impede que pedidos simultâneos passem juntos do teto. Espera até <paramref name="wait"/> pela vez e devolve
    /// falso se ela não chegou. Fora de uma transação a trava não vale: o pipeline dos comandos sempre abre uma.
    /// </summary>
    Task<bool> TryLockSending(TimeSpan wait, CancellationToken cancellationToken);

    Task Add(LoginChallenge challenge, CancellationToken cancellationToken);

    Task Update(LoginChallenge challenge, CancellationToken cancellationToken);
}

public interface IUserRepository
{
    Task<User?> Find(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// O usuário, ou nulo se não existe. Dentro de uma transação, trava o usuário até o fim dela: duas conclusões de
    /// cadastro simultâneas passam uma de cada vez, e a segunda já o encontra concluído.
    /// </summary>
    Task<User?> FindForUpdate(Guid id, CancellationToken cancellationToken);

    Task<User?> FindByPhone(PhoneNumber phone, CancellationToken cancellationToken);

    /// <summary>Os usuários que existem entre os ids dados (quem não existe fica de fora), em qualquer ordem. Só lê.</summary>
    Task<IReadOnlyList<User>> FindMany(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task Add(User user, CancellationToken cancellationToken);

    /// <summary>Grava só o instante do último login. O cadastro tem o seu próprio gravador, para um não pisar no outro.</summary>
    Task Update(User user, CancellationToken cancellationToken);

    /// <summary>Grava só o que o perfil muda: nome, papéis e aceite dos termos.</summary>
    Task UpdateProfile(User user, CancellationToken cancellationToken);

    /// <summary>Grava só o que diz respeito à foto de perfil: qual é e se a equipe a tirou.</summary>
    Task UpdatePhoto(User user, CancellationToken cancellationToken);
}

/// <summary>As fotos de perfil trocadas ou removidas que ainda precisam ser apagadas do armazenamento (ver <see cref="IDiscardedFiles"/>).</summary>
public interface IDiscardedPhotoRepository : IDiscardedFiles;

public interface ISessionRepository
{
    /// <summary>
    /// A sessão do token, ou nula se não existe. Dentro de uma transação, trava a sessão até o fim dela: duas trocas
    /// simultâneas do mesmo token passam uma de cada vez, e a segunda já o encontra trocado.
    /// </summary>
    Task<UserSession?> FindByTokenHash(string tokenHash, CancellationToken cancellationToken);

    Task Add(UserSession session, CancellationToken cancellationToken);

    Task Update(UserSession session, CancellationToken cancellationToken);

    /// <summary>Encerra todas as sessões da família que ainda não estão encerradas.</summary>
    Task RevokeFamily(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>Entrega o código ao celular. O provedor de SMS é decidido na infraestrutura.</summary>
public interface IOtpSender
{
    Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken);
}

/// <summary>
/// Entrega um texto avulso (um aviso) ao celular, no mesmo provedor do código de login. Uma tentativa só: quem quer
/// repetir decide por conta própria. O texto é ASCII e cabe num SMS só (quem chama confere).
/// </summary>
public interface ITextSender
{
    Task<Result> Send(PhoneNumber phone, string text, CancellationToken cancellationToken);
}

/// <summary>Gera o código e o resumo dele. O resumo é ligado ao celular: o código de um número não vale em outro.</summary>
public interface IOtpCodes
{
    string Generate();

    string Hash(PhoneNumber phone, string code);
}

public interface IRefreshTokens
{
    IssuedRefreshToken New();

    string Hash(string token);
}

public interface IAccessTokens
{
    AccessToken Issue(User user, DateTimeOffset now);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>O refresh token como o cliente o recebe (<see cref="Value"/>) e como o banco o guarda (<see cref="Hash"/>).</summary>
public sealed record IssuedRefreshToken(string Value, string Hash);
