using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Contracts;

/// <summary>
/// O que o módulo Identity oferece aos outros módulos para avisar uma pessoa por SMS. Quem avisa escreve o texto; o
/// Identity sabe o celular e o provedor. É uma tentativa só, sem repetição: quem quer repetir decide por conta própria,
/// com limite, porque repetir pode gastar outro crédito e entregar duas mensagens.
/// </summary>
public interface IUserTextMessages
{
    /// <summary>
    /// Manda o texto ao celular da pessoa. O texto tem de ser ASCII visível e caber num SMS só (até 160 caracteres), sem
    /// acento, para as operadoras não o trocarem nem o dividirem: o que não cumpre isso é erro de quem chama
    /// (<see cref="ArgumentException"/>). Falha com <c>identity.user.not_found</c> se a pessoa não existe mais e com
    /// <c>identity.text.send_failed</c> se o provedor não aceitou o SMS (o motivo vai só para o log).
    /// </summary>
    Task<Result> Send(Guid userId, string text, CancellationToken cancellationToken);
}
