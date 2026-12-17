using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application;

internal sealed class UserTextMessages(IUserRepository users, ITextSender sender) : IUserTextMessages
{
    /// <summary>O que cabe num SMS só em ASCII.</summary>
    internal const int MaximumLength = 160;

    public async Task<Result> Send(Guid userId, string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!IsSingleSegmentAscii(text))
        {
            // Sem repetir o texto: ele é de quem chama e pode trazer dados da pessoa.
            throw new ArgumentException($"O texto do SMS deve ter de 1 a {MaximumLength} caracteres, só ASCII visível.", nameof(text));
        }

        var user = await users.Find(userId, cancellationToken);
        return user is null
            ? Result.Failure(IdentityErrors.UserNotFound)
            : await sender.Send(user.Phone, text, cancellationToken);
    }

    private static bool IsSingleSegmentAscii(string text)
        => text.Length is >= 1 and <= MaximumLength && text.All(character => character is >= ' ' and < '\u007f');
}
