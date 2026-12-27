namespace Zelafy.Marketplace.Domain;

/// <summary>
/// Uma pessoa que quer ser avisada quando o Zelafy chegar a uma cidade. Guarda só quem é e qual cidade (o código do IBGE):
/// o celular fica no cadastro dela, e não é copiado para cá.
/// </summary>
public sealed class WaitingListEntry(Guid userId, int ibgeCode, DateTimeOffset createdAt)
{
    public Guid UserId { get; } = userId;

    public int IbgeCode { get; } = ibgeCode;

    public DateTimeOffset CreatedAt { get; } = createdAt;
}
