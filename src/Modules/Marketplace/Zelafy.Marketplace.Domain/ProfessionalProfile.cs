using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O que o profissional conta de si no passo 1 do "Atender pelo Zelafy": os serviços que faz, as cidades em que atende
/// e um texto opcional. Há um perfil por pessoa (o <see cref="UserId"/> é o próprio id do usuário do Identity, sem
/// ligação de banco entre os módulos) e ele pode ser trocado inteiro quando quiser. Também carrega a situação da
/// verificação dos documentos (<see cref="Status"/>): começa com documentos faltando, vai para análise quando a
/// pessoa manda os quatro e termina aprovada ou com um pedido de ajuste. Os documentos em si são
/// <see cref="VerificationDocument"/>.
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
        Status = VerificationStatus.Incomplete;
        ReviewNote = string.Empty;
    }

    public Guid UserId { get; }

    /// <summary>Os serviços que a pessoa atende, sem repetição e na ordem do catálogo; inclui os que a equipe desligou depois (ver <see cref="ProfileOptions"/>).</summary>
    public IReadOnlyList<string> Services => _services.AsReadOnly();

    /// <summary>As cidades em que a pessoa atende, sem repetição e na ordem do catálogo; inclui as que a equipe desligou depois.</summary>
    public IReadOnlyList<string> Cities => _cities.AsReadOnly();

    /// <summary>O texto "Sobre você", já normalizado; vazio quando a pessoa não escreveu.</summary>
    public string About { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Onde está a verificação dos documentos.</summary>
    public VerificationStatus Status { get; private set; }

    /// <summary>O motivo do pedido de ajuste, enquanto o estado for <see cref="VerificationStatus.NeedsAdjustment"/>; vazio nos demais.</summary>
    public string ReviewNote { get; private set; }

    /// <summary>Quando a pessoa mandou os documentos para análise pela última vez; nulo se ainda não mandou.</summary>
    public DateTimeOffset? SubmittedAt { get; private set; }

    /// <summary>Quando a equipe decidiu (aprovou ou pediu ajuste) pela última vez; nulo enquanto não decidiu, e de novo nulo se a pessoa manda outra vez.</summary>
    public DateTimeOffset? ReviewedAt { get; private set; }

    /// <summary>Quem da equipe decidiu (aprovou ou pediu ajuste) pela última vez; nulo enquanto não decidiu, e de novo nulo se a pessoa manda outra vez.</summary>
    public Guid? ReviewedBy { get; private set; }

    /// <summary>Se a pessoa ainda pode enviar, trocar e tirar documentos: antes de mandar para análise e depois de um pedido de ajuste.</summary>
    public bool AcceptsDocumentChanges => Status is VerificationStatus.Incomplete or VerificationStatus.NeedsAdjustment;

    public static Result<ProfessionalProfile> Create(
        Guid userId,
        IEnumerable<string?>? services,
        IEnumerable<string?>? cities,
        string? about,
        ProfileOptions options,
        DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O perfil precisa de uma pessoa.", nameof(userId));
        }

        var choice = Choose(services, cities, about, options, [], []);
        return choice.IsFailure
            ? Result.Failure<ProfessionalProfile>(choice.Error)
            : new ProfessionalProfile(userId, choice.Value.Services, choice.Value.Cities, choice.Value.About, now, now);
    }

    /// <summary>
    /// Troca o que a pessoa contou, tudo de uma vez: o que vem é o perfil como ela o quer agora (um serviço que ela
    /// tirou da lista sai). O que ela tinha e a equipe desligou fica guardado. Se algo for inválido, nada muda.
    /// </summary>
    public Result Replace(
        IEnumerable<string?>? services,
        IEnumerable<string?>? cities,
        string? about,
        ProfileOptions options,
        DateTimeOffset now)
    {
        var choice = Choose(services, cities, about, options, _services, _cities);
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

    /// <summary>
    /// A pessoa manda os documentos para análise. Só vale se ainda pode mexer neles (<see cref="AcceptsDocumentChanges"/>)
    /// e se os quatro tipos de <see cref="DocumentTypes.All"/> foram enviados; o pedido de ajuste antigo sai, porque a
    /// pessoa já respondeu a ele. Se algo falhar, nada muda.
    /// </summary>
    public Result Submit(IReadOnlyCollection<string> uploadedTypes, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(uploadedTypes);

        if (!AcceptsDocumentChanges)
        {
            return Result.Failure(MarketplaceErrors.VerificationLocked);
        }

        if (!DocumentTypes.All.All(uploadedTypes.Contains))
        {
            return Result.Failure(MarketplaceErrors.DocumentsMissing);
        }

        Status = VerificationStatus.InReview;
        ReviewNote = string.Empty;
        SubmittedAt = now;
        ReviewedAt = null;
        ReviewedBy = null;
        return Result.Success();
    }

    /// <summary>
    /// Quem da equipe aprova os documentos que estão em análise. Fica registrado quem decidiu e quando. Ninguém decide
    /// sobre o próprio cadastro (<see cref="MarketplaceErrors.CannotReviewOwnProfile"/>), nem que tenha o papel de Admin.
    /// </summary>
    public Result Approve(Guid reviewerId, DateTimeOffset now)
    {
        var allowed = CheckReviewer(reviewerId);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        Status = VerificationStatus.Approved;
        ReviewedAt = now;
        ReviewedBy = reviewerId;
        return Result.Success();
    }

    /// <summary>
    /// Quem da equipe pede um ajuste, com o motivo, nos documentos que estão em análise: a pessoa volta a poder trocá-los.
    /// Fica registrado quem decidiu e quando. Se algo falhar, nada muda.
    /// </summary>
    public Result RequestAdjustment(Guid reviewerId, string? note, DateTimeOffset now)
    {
        var allowed = CheckReviewer(reviewerId);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var reason = ReviewNotes.Normalize(note);
        if (reason.IsFailure)
        {
            return Result.Failure(reason.Error);
        }

        Status = VerificationStatus.NeedsAdjustment;
        ReviewNote = reason.Value;
        ReviewedAt = now;
        ReviewedBy = reviewerId;
        return Result.Success();
    }

    // O que vale para qualquer decisão: quem decide não é o dono do cadastro e o cadastro está em análise.
    private Result CheckReviewer(Guid reviewerId)
    {
        if (reviewerId == Guid.Empty)
        {
            throw new ArgumentException("A decisão precisa de quem decidiu.", nameof(reviewerId));
        }

        if (reviewerId == UserId)
        {
            return Result.Failure(MarketplaceErrors.CannotReviewOwnProfile);
        }

        return Status == VerificationStatus.InReview
            ? Result.Success()
            : Result.Failure(MarketplaceErrors.VerificationNotInReview);
    }

    private static Result<Choice> Choose(
        IEnumerable<string?>? services,
        IEnumerable<string?>? cities,
        string? about,
        ProfileOptions options,
        IReadOnlyList<string> heldServices,
        IReadOnlyList<string> heldCities)
    {
        ArgumentNullException.ThrowIfNull(options);

        var chosenServices = options.ChooseServices(services, heldServices);
        if (chosenServices.IsFailure)
        {
            return chosenServices.Error;
        }

        var chosenCities = options.ChooseCities(cities, heldCities);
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
