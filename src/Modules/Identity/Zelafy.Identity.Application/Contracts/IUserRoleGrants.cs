using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Contracts;

/// <summary>
/// O que o módulo Identity oferece aos outros módulos sobre os papéis da pessoa. É a única parte da aplicação do
/// Identity que outro módulo pode usar (uma regra de arquitetura confere): quem precisa de um papel pede por aqui,
/// sem conhecer o usuário, o repositório nem o banco do Identity. Quem chama de dentro de um comando já está na
/// transação do pipeline, então o papel e o que o outro módulo grava confirmam ou desfazem juntos.
/// </summary>
public interface IUserRoleGrants
{
    /// <summary>
    /// Dá o papel de profissional a quem já concluiu o cadastro. Quem já o tem continua como está (pode ser repetido).
    /// Trava o usuário até o fim da transação: quem pede em seguida, para a mesma pessoa, espera a sua vez.
    /// Falha com <c>identity.session.invalid</c> se a pessoa não existe mais e com <c>identity.profile.incomplete</c>
    /// se ela ainda não concluiu o cadastro.
    /// </summary>
    Task<Result> GrantProfessional(Guid userId, CancellationToken cancellationToken);
}
