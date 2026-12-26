using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Features.CompleteProfile;
using Zelafy.Identity.Application.Features.DirectLogin;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.UpdateProfile;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Identity;

// Dublês escritos à mão: guardam tudo em memória, o que basta para provar o que os handlers decidem.

/// <summary>Relógio que só anda quando o teste manda.</summary>
internal sealed class FixedClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

internal sealed class InMemoryChallenges : ILoginChallengeRepository
{
    public List<LoginChallenge> Items { get; } = [];

    /// <summary>Tudo o que foi entregue ao repositório para gravar: um handler que muda e não grava perde a mudança.</summary>
    public List<LoginChallenge> Updated { get; } = [];

    public Task<LoginChallenge?> FindLatest(PhoneNumber phone, CancellationToken cancellationToken)
        => Task.FromResult(Items.Where(item => item.Phone == phone).OrderByDescending(item => item.CreatedAt).FirstOrDefault());

    public Task<IReadOnlyList<DateTimeOffset>> CreatedSince(PhoneNumber phone, DateTimeOffset since, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<DateTimeOffset>>(
            [.. Items.Where(item => item.Phone == phone && item.CreatedAt > since).Select(item => item.CreatedAt).Order()]);

    /// <summary>As chamadas ao teto global, na ordem: prova que a recusa rápida vem antes da trava e que a conta se repete depois dela.</summary>
    public List<string> CapacityCalls { get; } = [];

    /// <summary>Quanto o handler aceitou esperar pela trava global na última vez que a pediu.</summary>
    public TimeSpan? LastSendingWait { get; private set; }

    /// <summary>Se a trava global está livre; o teste a prende para provar a resposta "ocupado".</summary>
    public bool SendingLockFree { get; set; } = true;

    /// <summary>O que acontece enquanto o handler espera a trava: outro pedido pode ter usado a última vaga.</summary>
    public Action? WhileWaitingForTheLock { get; set; }

    public Task<IReadOnlyList<DateTimeOffset>> NewestCreatedSince(DateTimeOffset since, int limit, CancellationToken cancellationToken)
    {
        CapacityCalls.Add(nameof(NewestCreatedSince));
        return Task.FromResult<IReadOnlyList<DateTimeOffset>>(
            [.. Items.Where(item => item.CreatedAt > since).Select(item => item.CreatedAt).OrderDescending().Take(limit)]);
    }

    public Task<bool> TryLockSending(TimeSpan wait, CancellationToken cancellationToken)
    {
        CapacityCalls.Add(nameof(TryLockSending));
        LastSendingWait = wait;
        WhileWaitingForTheLock?.Invoke();
        return Task.FromResult(SendingLockFree);
    }

    public Task Add(LoginChallenge challenge, CancellationToken cancellationToken)
    {
        Items.Add(challenge);
        return Task.CompletedTask;
    }

    public Task Update(LoginChallenge challenge, CancellationToken cancellationToken)
    {
        Updated.Add(challenge);
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryUsers : IUserRepository
{
    public List<User> Items { get; } = [];

    /// <summary>O que foi entregue para gravar o login (só o instante do último login).</summary>
    public List<User> Updated { get; } = [];

    /// <summary>O que foi entregue para gravar o cadastro (nome, papéis e aceite dos termos).</summary>
    public List<User> ProfilesUpdated { get; } = [];

    public Task<User?> Find(Guid id, CancellationToken cancellationToken)
        => Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

    /// <summary>Quantas vezes o usuário foi lido com trava: o cadastro precisa disso para dois envios não correrem juntos.</summary>
    public int LockedReads { get; private set; }

    public Task<User?> FindForUpdate(Guid id, CancellationToken cancellationToken)
    {
        LockedReads++;
        return Task.FromResult(Items.FirstOrDefault(item => item.Id == id));
    }

    public Task<User?> FindByPhone(PhoneNumber phone, CancellationToken cancellationToken)
        => Task.FromResult(Items.FirstOrDefault(item => item.Phone == phone));

    /// <summary>Quantas vezes o repositório foi perguntado por vários ids de uma vez (uma ida só, não uma por pessoa).</summary>
    public int ManyReads { get; private set; }

    public Task<IReadOnlyList<User>> FindMany(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ManyReads++;
        return Task.FromResult<IReadOnlyList<User>>([.. Items.Where(item => ids.Contains(item.Id))]);
    }

    public Task Add(User user, CancellationToken cancellationToken)
    {
        Items.Add(user);
        return Task.CompletedTask;
    }

    public Task Update(User user, CancellationToken cancellationToken)
    {
        Updated.Add(user);
        return Task.CompletedTask;
    }

    public Task UpdateProfile(User user, CancellationToken cancellationToken)
    {
        ProfilesUpdated.Add(user);
        return Task.CompletedTask;
    }

    /// <summary>O que foi entregue para gravar a foto de perfil.</summary>
    public List<User> PhotosUpdated { get; } = [];

    /// <summary>Gravar a foto falha: o banco caiu depois de o arquivo novo já estar guardado.</summary>
    public bool FailOnPhoto { get; set; }

    public Task UpdatePhoto(User user, CancellationToken cancellationToken)
    {
        if (FailOnPhoto)
        {
            throw new InvalidOperationException("banco fora do ar");
        }

        PhotosUpdated.Add(user);
        return Task.CompletedTask;
    }
}

internal sealed class InMemorySessions : ISessionRepository
{
    public List<UserSession> Items { get; } = [];

    public List<UserSession> Updated { get; } = [];

    public Task<UserSession?> FindByTokenHash(string tokenHash, CancellationToken cancellationToken)
        => Task.FromResult(Items.FirstOrDefault(item => item.TokenHash == tokenHash));

    public Task Add(UserSession session, CancellationToken cancellationToken)
    {
        Items.Add(session);
        return Task.CompletedTask;
    }

    public Task Update(UserSession session, CancellationToken cancellationToken)
    {
        Updated.Add(session);
        return Task.CompletedTask;
    }

    public Task RevokeFamily(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var session in Items.Where(item => item.FamilyId == familyId))
        {
            session.Revoke(now);
        }

        return Task.CompletedTask;
    }
}

internal sealed record SentCode(PhoneNumber Phone, string Code);

internal sealed class RecordingOtpSender : IOtpSender
{
    public List<SentCode> Sent { get; } = [];

    /// <summary>O que o envio devolve; os testes trocam por uma falha quando precisam.</summary>
    public Result Outcome { get; set; } = Result.Success();

    public Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        Sent.Add(new SentCode(phone, code));
        return Task.FromResult(Outcome);
    }
}

internal sealed record SentText(PhoneNumber Phone, string Text);

internal sealed class RecordingTextSender : ITextSender
{
    public List<SentText> Sent { get; } = [];

    /// <summary>O que o envio devolve; os testes trocam por uma falha quando precisam.</summary>
    public Result Outcome { get; set; } = Result.Success();

    public Task<Result> Send(PhoneNumber phone, string text, CancellationToken cancellationToken)
    {
        Sent.Add(new SentText(phone, text));
        return Task.FromResult(Outcome);
    }
}

/// <summary>Códigos previsíveis (111111, 222222, ...) e um resumo ligado ao celular, como o de verdade.</summary>
internal sealed class SequentialOtpCodes : IOtpCodes
{
    private int _count;

    public string Generate() => (++_count * 111111).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public string Hash(PhoneNumber phone, string code) => $"hash({phone.E164}|{code})";
}

internal sealed class SequentialRefreshTokens : IRefreshTokens
{
    private int _count;

    public IssuedRefreshToken New()
    {
        var value = $"refresh-{++_count}";
        return new IssuedRefreshToken(value, Hash(value));
    }

    public string Hash(string token) => $"hash({token})";
}

internal sealed class FakeAccessTokens : IAccessTokens
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>O token de mentira diz quem é e, quando há, os papéis: prova que o token foi emitido depois de os papéis existirem.</summary>
    public AccessToken Issue(User user, DateTimeOffset now)
        => new(
            user.Roles.Count == 0 ? $"access:{user.Id}" : $"access:{user.Id}:{string.Join(',', user.Roles.Select(UserRoles.Code))}",
            now + Lifetime);
}

/// <summary>Tudo o que os handlers do Identity precisam, ligado e pronto, com o relógio nas mãos do teste.</summary>
internal sealed class IdentityWorld
{
    public const string Phone = "(47) 99123-4567";

    public const string PhoneE164 = "+5547991234567";

    public const string OtherPhone = "(47) 99000-1111";

    public static readonly DateTimeOffset Start = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    public FixedClock Clock { get; } = new(Start);

    public InMemoryChallenges Challenges { get; } = new();

    public InMemoryUsers Users { get; } = new();

    public InMemorySessions Sessions { get; } = new();

    public RecordingOtpSender Sender { get; } = new();

    public SequentialOtpCodes Codes { get; } = new();

    public SequentialRefreshTokens RefreshTokens { get; } = new();

    public FakeAccessTokens AccessTokens { get; } = new();

    public OtpOptions Otp { get; } = new();

    /// <summary>Entrar sem código: desligado, como o padrão; o teste liga.</summary>
    public DirectLoginOptions DirectLogin { get; } = new();

    public TermsOptions Terms { get; } = new() { Version = "teste-1" };

    public SessionOptions SessionPolicy { get; } = new();

    public string LastSentCode => Sender.Sent[^1].Code;

    public RequestLoginCodeHandler RequestHandler()
        => new(Challenges, Codes, Sender, Options.Create(Otp), Clock);

    public VerifyLoginCodeHandler VerifyHandler()
        => new(Challenges, Users, Codes, Logins(), Options.Create(Otp), Clock);

    public DirectLoginHandler DirectHandler()
        => new(Challenges, Users, Logins(), Options.Create(DirectLogin), Clock);

    public RefreshSessionHandler RefreshHandler()
        => new(Sessions, Users, RefreshTokens, Issuer(), Clock);

    public LogoutHandler LogoutHandler() => new(Sessions, RefreshTokens, Clock);

    public CompleteProfileHandler ProfileHandler()
        => new(Users, AccessTokens, Options.Create(Terms), Clock);

    public async Task<Result<CompletedProfile>> CompleteProfile(
        Guid userId, string name = "Maria Souza", string role = "client", bool acceptedTerms = true)
        => await ProfileHandler().Handle(new CompleteProfileCommand(userId, name, role, acceptedTerms), default);

    public UpdateProfileHandler RenameHandler() => new(Users);

    public async Task<Result<CurrentUser>> Rename(Guid userId, string name)
        => await RenameHandler().Handle(new UpdateProfileCommand(userId, name), default);

    public async Task<LoginCodeRequest> RequestCode(string phone = Phone)
        => (await RequestHandler().Handle(new RequestLoginCodeCommand(phone), default)).Value;

    public async Task<LoginCodeVerification> Confirm(string code, string phone = Phone)
        => (await VerifyHandler().Handle(new VerifyLoginCodeCommand(phone, code), default)).Value;

    public async Task<SessionRefresh> Refresh(string refreshToken)
        => (await RefreshHandler().Handle(new RefreshSessionCommand(refreshToken), default)).Value;

    /// <summary>Pede o código e o confirma: devolve a sessão aberta.</summary>
    public async Task<Session> SignIn(string phone = Phone)
    {
        await RequestCode(phone);
        var verification = await Confirm(LastSentCode, phone);
        return verification.Session!;
    }

    public async Task<Result<DirectLoginResult>> EnterDirectly(string phone = Phone)
        => await DirectHandler().Handle(new DirectLoginCommand(phone), default);

    private LoginSessions Logins() => new(Users, Issuer());

    private SessionIssuer Issuer() => new(Sessions, RefreshTokens, AccessTokens, Options.Create(SessionPolicy));
}

internal static class IdentityWorldExtensions
{
    public const string WrongCode = "000000";

    /// <summary>Pede o código e erra até o bloqueio: o celular fica em pausa.</summary>
    public static async Task<LoginCodeVerification> LockThePhone(this IdentityWorld world)
    {
        await world.RequestCode();
        LoginCodeVerification last = null!;
        for (var attempt = 0; attempt < world.Otp.MaxAttempts; attempt++)
        {
            last = await world.Confirm(WrongCode);
        }

        return last;
    }
}
