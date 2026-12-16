using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application.Abstractions;

// Os repositórios gravam na hora (sem "salvar depois"): a transação do comando, aberta pelo pipeline, é que
// confirma ou desfaz tudo junto, inclusive o que o Identity gravou na mesma transação.
public interface IProfessionalProfileRepository
{
    /// <summary>O perfil da pessoa, ou nulo se ela ainda não o preencheu.</summary>
    Task<ProfessionalProfile?> Find(Guid userId, CancellationToken cancellationToken);

    Task Add(ProfessionalProfile profile, CancellationToken cancellationToken);

    /// <summary>Grava o que o perfil troca: serviços, cidades, texto e o instante da troca.</summary>
    Task Update(ProfessionalProfile profile, CancellationToken cancellationToken);
}
