using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.GetVerificationCase;

/// <summary>
/// Um cadastro aberto no painel do Admin. Só existe para quem já mandou os documentos (em análise, aprovado ou com
/// pedido de ajuste); de quem ainda não mandou, a resposta é "não encontrado".
/// </summary>
public sealed record GetVerificationCaseQuery(Guid UserId) : IQuery<VerificationCaseView>;

/// <summary>
/// O que quem confere vê do cadastro: o nome inteiro, o celular só mascarado ("(47) 9****-1234"), o que a pessoa
/// contou de si e os documentos que enviou. O <paramref name="Status"/> é o código da verificação; o
/// <paramref name="Note"/> é o motivo do pedido de ajuste (vazio nos demais); <paramref name="ReviewedBy"/> é o nome
/// curto de quem decidiu (nulo se ninguém decidiu ainda);
/// <paramref name="PhotoId"/> diz se a pessoa tem foto de perfil, e qual (muda a cada troca).
/// </summary>
public sealed record VerificationCaseView(
    Guid UserId,
    string Status,
    string FullName,
    string ShortName,
    string MaskedPhone,
    IReadOnlyList<string> Services,
    IReadOnlyList<string> Cities,
    string About,
    string Note,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewedBy,
    Guid? PhotoId,
    IReadOnlyList<VerificationCaseDocument> Documents);

/// <summary>Um documento do cadastro, como o painel o lista: o tipo, o nome e o tamanho, o tipo do arquivo e quando foi enviado.</summary>
public sealed record VerificationCaseDocument(string Type, string FileName, long SizeBytes, string ContentType, DateTimeOffset UploadedAt);
