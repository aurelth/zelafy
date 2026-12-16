using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O que o profissional conta de si no passo 1 do "Atender pelo Zelafy": os serviços que faz, as cidades em que atende
/// e um texto opcional. Há um perfil por pessoa (o <see cref="UserId"/> é o próprio id do usuário do Identity, sem
/// ligação de banco entre os módulos) e ele pode ser trocado inteiro quando quiser. Os documentos e a situação da
/// verificação são de outra etapa e entram aqui depois.
/// </summary>
public sealed class ProfessionalProfile
{
    private readonly List<string> _services;
    private readonly List<string> _cities;

    private ProfessionalProfile(
        Guid userId,
        IReadOnlyList<string> services,
        IReadOnlyList<string> cities,
        string about,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        UserId = userId;
        _services = [.. services];
        _cities = [.. cities];
        About = about;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public Guid UserId { get; }

    /// <summary>Os serviços que a pessoa atende, sem repetição e na ordem do catálogo (<see cref="OfferedServices.All"/>).</summary>
    public IReadOnlyList<string> Services => _services.AsReadOnly();

    /// <summary>As cidades em que a pessoa atende, sem repetição e na ordem da lista (<see cref="ServedCities.All"/>).</summary>
    public IReadOnlyList<string> Cities => _cities.AsReadOnly();

    /// <summary>O texto "Sobre você", já normalizado; vazio quando a pessoa não escreveu.</summary>
    public string About { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Result<ProfessionalProfile> Create(
        Guid userId,
        IEnumerable<string?>? services,
        IEnumerable<string?>? cities,
        string? about,
        DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O perfil precisa de uma pessoa.", nameof(userId));
        }

        var choice = Choose(services, cities, about);
        return choice.IsFailure
            ? Result.Failure<ProfessionalProfile>(choice.Error)
            : new ProfessionalProfile(userId, choice.Value.Services, choice.Value.Cities, choice.Value.About, now, now);
    }

    /// <summary>
    /// Troca o que a pessoa contou, tudo de uma vez: o que vem é o perfil como ela o quer agora (um serviço que ela
    /// tirou da lista sai). Se algo for inválido, nada muda.
    /// </summary>
    public Result Replace(IEnumerable<string?>? services, IEnumerable<string?>? cities, string? about, DateTimeOffset now)
    {
        var choice = Choose(services, cities, about);
        if (choice.IsFailure)
        {
            return Result.Failure(choice.Error);
        }

        _services.Clear();
        _services.AddRange(choice.Value.Services);
        _cities.Clear();
        _cities.AddRange(choice.Value.Cities);
        About = choice.Value.About;
        UpdatedAt = now;
        return Result.Success();
    }

    private static Result<Choice> Choose(
        IEnumerable<string?>? services,
        IEnumerable<string?>? cities,
        string? about)
    {
        var chosenServices = OfferedServices.Choose(services);
        if (chosenServices.IsFailure)
        {
            return chosenServices.Error;
        }

        var chosenCities = ServedCities.Choose(cities);
        if (chosenCities.IsFailure)
        {
            return chosenCities.Error;
        }

        var text = ProfessionalAbout.Normalize(about);
        if (text.IsFailure)
        {
            return text.Error;
        }

        return new Choice(chosenServices.Value, chosenCities.Value, text.Value);
    }

    private sealed record Choice(IReadOnlyList<string> Services, IReadOnlyList<string> Cities, string About);
}
