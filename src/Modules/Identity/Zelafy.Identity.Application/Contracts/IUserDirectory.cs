namespace Zelafy.Identity.Application.Contracts;

/// <summary>
/// O que o módulo Identity mostra aos outros módulos sobre quem é a pessoa: o nome e o celular mascarado, nunca o
/// celular inteiro. Quem precisa de nomes (o painel do Admin, por exemplo) pede por aqui, sem conhecer o usuário, o
/// repositório nem o banco do Identity.
/// </summary>
public interface IUserDirectory
{
    /// <summary>
    /// Os cartões das pessoas que existem e já concluíram o cadastro, por id. Quem não existe ou ainda não tem nome fica
    /// de fora do resultado. Só lê: pode ser usado fora de uma transação.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, UserCard>> Find(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}

/// <summary>Quem a pessoa é, para quem confere o cadastro dela.</summary>
/// <param name="UserId">O id da pessoa.</param>
/// <param name="FullName">O nome inteiro, como ela o escreveu.</param>
/// <param name="ShortName">O primeiro nome e a inicial do último ("Carlos S.").</param>
/// <param name="MaskedPhone">O celular com o meio escondido, como "(47) 9****-1234".</param>
/// <param name="PhotoId">Qual é a foto de perfil (muda a cada troca), ou nulo se a pessoa não tem.</param>
public sealed record UserCard(Guid UserId, string FullName, string ShortName, string MaskedPhone, Guid? PhotoId);
