using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Domain;

/// <summary>
/// Quem entra no Zelafy, identificado pelo celular. O cadastro (nome, papel e aceite dos termos) é um passo seguinte
/// ao primeiro login: quem entrou e ainda não o concluiu existe, mas não tem nome nem papéis.
/// </summary>
public sealed class User
{
    /// <summary>O maior tamanho da versão dos termos: é o que cabe na coluna.</summary>
    public const int MaxTermsVersionLength = 32;

    private readonly List<UserRole> _roles;

    private User(
        Guid id,
        PhoneNumber phone,
        DateTimeOffset createdAt,
        DateTimeOffset lastLoginAt,
        PersonName? name,
        IReadOnlyList<UserRole> roles,
        string? termsVersion,
        DateTimeOffset? termsAcceptedAt,
        Guid? photoId,
        bool photoRemovedByTeam)
    {
        Id = id;
        Phone = phone;
        CreatedAt = createdAt;
        LastLoginAt = lastLoginAt;
        Name = name;
        _roles = [.. roles];
        TermsVersion = termsVersion;
        TermsAcceptedAt = termsAcceptedAt;
        PhotoId = photoId;
        PhotoRemovedByTeam = photoRemovedByTeam;
    }

    public Guid Id { get; }

    public PhoneNumber Phone { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset LastLoginAt { get; private set; }

    /// <summary>O nome, nulo enquanto o cadastro não foi concluído.</summary>
    public PersonName? Name { get; private set; }

    /// <summary>Os papéis da pessoa, sem repetição e na ordem em que foram dados. Vazio até o cadastro ser concluído.</summary>
    public IReadOnlyList<UserRole> Roles => _roles.AsReadOnly();

    /// <summary>A versão dos Termos de Uso e da Política de Privacidade que a pessoa aceitou (LGPD).</summary>
    public string? TermsVersion { get; private set; }

    /// <summary>Quando a pessoa aceitou os termos.</summary>
    public DateTimeOffset? TermsAcceptedAt { get; private set; }

    /// <summary>A foto de perfil de agora, nulo se a pessoa não tem. Cada foto enviada ganha um id novo: trocar de foto troca o id.</summary>
    public Guid? PhotoId { get; private set; }

    /// <summary>Verdadeiro depois que a equipe tirou a foto, até a pessoa enviar outra: é o que faz a tela avisar.</summary>
    public bool PhotoRemovedByTeam { get; private set; }

    /// <summary>Onde está a foto de agora no armazenamento, nulo se não há.</summary>
    public string? PhotoKey => PhotoId is { } photoId ? PhotoKeyOf(Id, photoId) : null;

    public bool IsProfileComplete => Name is not null;

    public static User Register(Guid id, PhoneNumber phone, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(phone);
        return new User(id, phone, now, now, null, [], null, null, null, false);
    }

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now;

    /// <summary>
    /// Conclui o cadastro: guarda o nome, o papel com que a pessoa quer começar (cliente ou profissional: o Admin
    /// nunca é papel de partida) e o aceite dos termos (versão e instante). Só vale uma vez: depois disso o cadastro
    /// está concluído. Trocar o nome é <see cref="Rename"/>; dar outro papel é outra funcionalidade.
    /// </summary>
    public Result CompleteProfile(PersonName name, UserRole startingRole, string termsVersion, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(termsVersion);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(termsVersion.Length, MaxTermsVersionLength);
        if (!Enum.IsDefined(startingRole) || startingRole == UserRole.Admin)
        {
            throw new ArgumentOutOfRangeException(nameof(startingRole), startingRole, "Papel desconhecido ou que não se escolhe no cadastro.");
        }

        if (IsProfileComplete)
        {
            return Result.Failure(IdentityErrors.ProfileAlreadyCompleted);
        }

        Name = name;
        _roles.Add(startingRole);
        TermsVersion = termsVersion;
        TermsAcceptedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Troca o nome de quem já concluiu o cadastro. Antes disso não há o que trocar: o nome nasce no cadastro, junto
    /// do aceite dos termos, e é lá que ele deve ser dado.
    /// </summary>
    public Result Rename(PersonName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (!IsProfileComplete)
        {
            return Result.Failure(IdentityErrors.ProfileIncomplete);
        }

        Name = name;
        return Result.Success();
    }

    /// <summary>
    /// Dá mais um papel a quem já concluiu o cadastro (por exemplo, o de profissional a quem entrou como cliente).
    /// Quem já tem o papel continua como está: dar de novo não repete nem falha, para a ação poder ser repetida.
    /// Antes do cadastro não há papel a somar: os papéis nascem junto com o nome e o aceite dos termos.
    /// </summary>
    public Result GrantRole(UserRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "Papel desconhecido.");
        }

        if (!IsProfileComplete)
        {
            return Result.Failure(IdentityErrors.ProfileIncomplete);
        }

        if (!_roles.Contains(role))
        {
            _roles.Add(role);
        }

        return Result.Success();
    }

    /// <summary>
    /// Passa a usar a foto dada (o id dela). Só para quem já concluiu o cadastro, como o nome. Uma foto nova encerra o
    /// aviso de que a equipe tirou a anterior.
    /// </summary>
    public Result ChangePhoto(Guid photoId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(photoId, Guid.Empty);

        if (!IsProfileComplete)
        {
            return Result.Failure(IdentityErrors.ProfileIncomplete);
        }

        PhotoId = photoId;
        PhotoRemovedByTeam = false;
        return Result.Success();
    }

    /// <summary>A própria pessoa tira a foto. Sem foto não há o que fazer (e um aviso da equipe continua valendo).</summary>
    public void RemovePhoto() => PhotoId = null;

    /// <summary>A equipe tira a foto (imprópria, ou que não mostra a pessoa). Sem foto não há o que tirar nem o que avisar.</summary>
    public void TakeDownPhoto()
    {
        if (PhotoId is null)
        {
            return;
        }

        PhotoId = null;
        PhotoRemovedByTeam = true;
    }

    /// <summary>Onde fica cada foto no armazenamento: uma pasta própria, separada da dos documentos.</summary>
    public static string PhotoKeyOf(Guid userId, Guid photoId) => $"profile-photos/{userId:N}/{photoId:N}";
}
