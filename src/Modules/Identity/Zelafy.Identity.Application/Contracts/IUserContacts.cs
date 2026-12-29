namespace Zelafy.Identity.Application.Contracts;

/// <summary>
/// O celular inteiro de uma pessoa, para outro módulo mostrar a quem já tem direito a ele: hoje, só as duas partes de uma
/// contratação paga. Fica separado do <see cref="IUserDirectory"/>, que nunca o mostra, para cada uso dele ser fácil de achar.
/// </summary>
public interface IUserContacts
{
    /// <summary>O celular no formato internacional (<c>+5547900000000</c>), ou nulo se a pessoa não existe mais.</summary>
    Task<string?> FindPhone(Guid userId, CancellationToken cancellationToken);
}
