using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.SaveProfessionalProfile;

internal sealed class SaveProfessionalProfileHandler(
    IUserRoleGrants roles,
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    ICatalogRepository catalog,
    TimeProvider time)
    : ICommandHandler<SaveProfessionalProfileCommand, ProfessionalProfileView>
{
    public async Task<Result<ProfessionalProfileView>> Handle(SaveProfessionalProfileCommand command, CancellationToken cancellationToken)
    {
        // O papel vem primeiro: ele trava a pessoa no Identity até o fim da transação, então dois envios da mesma pessoa
        // passam um de cada vez, e o segundo já encontra o perfil do primeiro (troca em vez de criar). Se a pessoa não
        // existe ou não concluiu o cadastro, é aqui que a resposta sai, antes de qualquer gravação do perfil. Se algo
        // falhar depois, a transação do pipeline desfaz o papel junto.
        var granted = await roles.GrantProfessional(command.UserId, cancellationToken);
        if (granted.IsFailure)
        {
            return Result.Failure<ProfessionalProfileView>(granted.Error);
        }

        var now = time.GetUtcNow();
        var profile = await profiles.Find(command.UserId, cancellationToken);
        var options = await catalog.LoadProfileOptions(cancellationToken);

        // O validador já recusou escolhas inválidas; o domínio confere de novo para o handler não depender de quem o chama.
        if (profile is null)
        {
            var created = ProfessionalProfile.Create(command.UserId, command.Services, command.Cities, command.About, options, now);
            if (created.IsFailure)
            {
                return Result.Failure<ProfessionalProfileView>(created.Error);
            }

            profile = created.Value;
            await profiles.Add(profile, cancellationToken);

            // Um perfil que acaba de nascer ainda não tem documento nenhum.
            return ProfessionalProfileViews.Of(profile, [], options);
        }
        else
        {
            var replaced = profile.Replace(command.Services, command.Cities, command.About, options, now);
            if (replaced.IsFailure)
            {
                return Result.Failure<ProfessionalProfileView>(replaced.Error);
            }

            await profiles.Update(profile, cancellationToken);
        }

        return ProfessionalProfileViews.Of(profile, await documents.List(command.UserId, cancellationToken), options);
    }
}
