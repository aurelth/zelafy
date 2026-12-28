using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application.Abstractions;

/// <summary>A lista de espera das cidades que o Zelafy ainda não atende.</summary>
public interface IWaitingListRepository
{
    Task<bool> Contains(Guid userId, int ibgeCode, CancellationToken cancellationToken);

    /// <summary>Põe a pessoa na lista. Se ela já está, não muda nada: vale a data em que entrou.</summary>
    Task Add(WaitingListEntry entry, CancellationToken cancellationToken);

    /// <summary>
    /// Tira da lista quem espera por uma cidade que já está ligada e cria o aviso de cada um, numa instrução só: ninguém
    /// sai da lista sem aviso, nem recebe dois.
    /// </summary>
    Task CallOpenCities(DateTimeOffset now, CancellationToken cancellationToken);
}
