using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.ListVerificationQueue;

/// <summary>
/// A lista do painel do Admin: os cadastros de um estado e quantos há em cada estado (os números das três abas).
/// <paramref name="Status"/> é o código do estado (<c>in-review</c>, <c>approved</c> ou <c>needs-adjustment</c>); sem
/// ele, os cadastros que esperam análise. Quem espera análise vem do mais antigo ao mais novo; os decididos, do mais
/// recente ao mais antigo. A lista tem no máximo <see cref="ListVerificationQueueHandler.MaxItems"/> itens: os
/// números dizem quantos há de verdade.
/// </summary>
public sealed record ListVerificationQueueQuery(string? Status) : IQuery<VerificationQueueView>;

/// <summary>A lista de um estado e os números das três abas.</summary>
public sealed record VerificationQueueView(VerificationCountsView Counts, IReadOnlyList<VerificationQueueItem> Items);

/// <summary>Quantos cadastros há em cada estado que o Admin confere.</summary>
public sealed record VerificationCountsView(int InReview, int Approved, int NeedsAdjustment);

/// <summary>
/// Uma linha da lista: o nome curto ("Carlos D."), os códigos dos serviços e das cidades (os nomes estão no
/// catálogo do painel) e quando o cadastro foi enviado e decidido (nulo enquanto não aconteceu), e qual é a
/// foto de perfil (nulo se não tem). Nada de celular nem de documento.
/// </summary>
public sealed record VerificationQueueItem(
    Guid UserId,
    string ShortName,
    IReadOnlyList<string> Services,
    IReadOnlyList<string> Cities,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    Guid? PhotoId);
