using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.GetVerificationDocument;

/// <summary>
/// A foto de um dos documentos de um cadastro, para o Admin conferir. Só existe para cadastros que já foram para
/// análise. O <paramref name="Type"/> é o código do documento (<c>id-front</c>, <c>id-back</c>, <c>selfie</c> ou <c>proof-of-address</c>).
/// </summary>
public sealed record GetVerificationDocumentQuery(Guid UserId, string? Type) : IQuery<VerificationDocumentContent>;

/// <summary>
/// A foto aberta para leitura e o tipo do arquivo (JPG ou PNG). Quem recebe é dono do fluxo e o descarta: entregar a
/// foto ao navegador (<c>Results.Stream</c>) já faz isso.
/// </summary>
public sealed record VerificationDocumentContent(Stream Content, string ContentType);
