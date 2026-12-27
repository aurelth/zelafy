using FluentValidation;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.SaveProfessionalProfile;

/// <summary>
/// O passo 1 do "Atender pelo Zelafy": salva os serviços, as cidades e o texto "Sobre você" e, na primeira vez, dá à
/// pessoa o papel de profissional. Salvar de novo troca o perfil inteiro (a tela diz "você pode mudar depois"). O
/// <paramref name="UserId"/> vem do token de acesso, já validado pela API. A resposta é o perfil como ficou.
/// </summary>
public sealed record SaveProfessionalProfileCommand(
    Guid UserId,
    IReadOnlyList<string?> Services,
    IReadOnlyList<string?> Cities,
    string About) : ICommand<ProfessionalProfileView>;

internal sealed class SaveProfessionalProfileValidator : AbstractValidator<SaveProfessionalProfileCommand>
{
    public SaveProfessionalProfileValidator(ICatalogRepository catalog)
    {
        ProfileOptions? loaded = null;

        // O catálogo é lido uma vez por conferência, para as duas listas olharem a mesma versão dele.
        async Task<ProfileOptions> Options(CancellationToken cancellationToken)
            => loaded ??= await catalog.LoadProfileOptions(cancellationToken);

        // Cada campo tem o seu erro, para a tela mostrar o aviso onde a pessoa precisa mexer.
        RuleFor(command => command.Services)
            .MustAsync(async (services, cancellationToken) => (await Options(cancellationToken)).ChooseServices(services, []).IsSuccess)
            .WithErrorCode(MarketplaceErrors.InvalidServices.Code)
            .WithMessage(MarketplaceErrors.InvalidServices.Description);

        RuleFor(command => command.Cities)
            .MustAsync(async (cities, cancellationToken) => (await Options(cancellationToken)).ChooseCities(cities, []).IsSuccess)
            .WithErrorCode(MarketplaceErrors.InvalidCities.Code)
            .WithMessage(MarketplaceErrors.InvalidCities.Description);

        RuleFor(command => command.About)
            .Must(about => ProfessionalAbout.Normalize(about).IsSuccess)
            .WithErrorCode(MarketplaceErrors.InvalidAbout.Code)
            .WithMessage(MarketplaceErrors.InvalidAbout.Description);
    }
}
