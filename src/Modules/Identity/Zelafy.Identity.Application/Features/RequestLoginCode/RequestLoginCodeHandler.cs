using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.RequestLoginCode;

internal sealed class RequestLoginCodeHandler(
    ILoginChallengeRepository challenges,
    IOtpCodes codes,
    IOtpSender sender,
    IOptions<OtpOptions> options,
    TimeProvider time)
    : ICommandHandler<RequestLoginCodeCommand, LoginCodeRequest>
{
    private static readonly TimeSpan RequestWindow = TimeSpan.FromHours(1);

    private static readonly TimeSpan DayWindow = TimeSpan.FromHours(24);

    // Quanto o pedido espera pela vez de enviar. O envio mais lento que alguém pode estar fazendo é o prazo do provedor
    // (10 s por padrão); esperar menos que isso evita uma fila de requisições presas atrás de um provedor fora do ar.
    private static readonly TimeSpan SendingTurnWait = TimeSpan.FromSeconds(3);

    private static readonly TimeSpan BusyRetry = TimeSpan.FromSeconds(5);

    public async Task<Result<LoginCodeRequest>> Handle(RequestLoginCodeCommand command, CancellationToken cancellationToken)
    {
        var parsed = PhoneNumber.Create(command.Phone);
        if (parsed.IsFailure)
        {
            return Result.Failure<LoginCodeRequest>(parsed.Error);
        }

        var phone = parsed.Value;
        var policy = options.Value;
        var now = time.GetUtcNow();

        var screening = await Screen(phone, policy, now, cancellationToken);
        if (screening.Refusal is not null)
        {
            return screening.Refusal;
        }

        var capacityRefusal = await CheckSmsCapacity(phone, policy, now, cancellationToken);
        if (capacityRefusal is not null)
        {
            return capacityRefusal;
        }

        var code = codes.Generate();
        var challenge = LoginChallenge.Issue(Guid.CreateVersion7(now), phone, codes.Hash(phone, code), now, policy.CodeLifetime);
        await challenges.Add(challenge, cancellationToken);

        // Se o envio falhar, o comando falha e o pipeline desfaz o desafio: ninguém fica com um código que não chegou.
        var sent = await sender.Send(phone, code, cancellationToken);
        if (sent.IsFailure)
        {
            return Result.Failure<LoginCodeRequest>(sent.Error);
        }

        // Este pedido também conta na hora: o que sobra é o limite menos os da janela e menos este (nunca negativo:
        // com o limite já atingido o pedido foi recusado antes).
        var requestsLeft = policy.MaxRequestsPerHour - screening.RequestsInWindow - 1;
        return new LoginCodeRequest(
            LoginCodeRequestStatus.Sent,
            RetryAfter.Seconds(policy.ResendInterval),
            phone.Masked,
            requestsLeft);
    }

    /// <summary>Quem recusa o pedido (se alguém) e quantos pedidos o celular já fez na última hora.</summary>
    private sealed record Screening(LoginCodeRequest? Refusal, int RequestsInWindow);

    private async Task<Screening> Screen(
        PhoneNumber phone,
        OtpOptions policy,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var latest = await challenges.FindLatest(phone, cancellationToken);

        if (latest is { LockedUntil: { } lockedUntil } && latest.IsLocked(now))
        {
            return Refused(LoginCodeRequestStatus.Locked, lockedUntil - now, phone);
        }

        if (latest is not null && latest.CreatedAt + policy.ResendInterval > now)
        {
            return Refused(LoginCodeRequestStatus.WaitToResend, latest.CreatedAt + policy.ResendInterval - now, phone);
        }

        var recent = await challenges.CreatedSince(phone, now - RequestWindow, cancellationToken);
        if (recent.Count >= policy.MaxRequestsPerHour)
        {
            // Libera quando o pedido mais antigo que ainda conta sair da janela de uma hora.
            var oldestThatCounts = recent[recent.Count - policy.MaxRequestsPerHour];
            return Refused(LoginCodeRequestStatus.TooManyRequests, oldestThatCounts + RequestWindow - now, phone);
        }

        return new Screening(null, recent.Count);
    }

    /// <summary>
    /// O teto de SMS do sistema inteiro. A trava global fica com este pedido até o fim da transação, que é depois do
    /// envio: só um pedido por vez confere o teto e envia, e é isso que o faz valer com pedidos simultâneos.
    /// </summary>
    private async Task<LoginCodeRequest?> CheckSmsCapacity(
        PhoneNumber phone,
        OtpOptions policy,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Primeiro sem a trava: com o teto já atingido a recusa é imediata e ninguém entra na fila de quem está enviando.
        var refusal = await SmsCapacityRefusal(phone, policy, now, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!await challenges.TryLockSending(SendingTurnWait, cancellationToken))
        {
            return Refusal(LoginCodeRequestStatus.SmsBusy, BusyRetry, phone);
        }

        // De novo, agora com a trava: enquanto esperava a vez, outro pedido pode ter usado a última vaga.
        return await SmsCapacityRefusal(phone, policy, now, cancellationToken);
    }

    private async Task<LoginCodeRequest?> SmsCapacityRefusal(
        PhoneNumber phone,
        OtpOptions policy,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Do mais novo ao mais antigo, no máximo o teto do dia: o teto da hora cabe nessa lista (nunca é maior que o do dia).
        var issued = await challenges.NewestCreatedSince(now - DayWindow, policy.MaxSmsPerDay, cancellationToken);

        // Abre vaga quando o SMS que está no limite sai da janela: o último dos que ainda contam.
        TimeSpan? dayWait = issued.Count >= policy.MaxSmsPerDay
            ? issued[policy.MaxSmsPerDay - 1] + DayWindow - now
            : null;

        var hourStart = now - RequestWindow;
        var inTheLastHour = issued.TakeWhile(at => at > hourStart).Count();
        TimeSpan? hourWait = inTheLastHour >= policy.MaxSmsPerHour
            ? issued[policy.MaxSmsPerHour - 1] + RequestWindow - now
            : null;

        if (dayWait is null && hourWait is null)
        {
            return null;
        }

        // Quando os dois estão no teto, vale o que demora mais para abrir vaga: o outro abriria e o pedido ainda seria recusado.
        return dayWait is not null && (hourWait is null || dayWait >= hourWait)
            ? Refusal(LoginCodeRequestStatus.DailySmsLimitReached, dayWait.Value, phone)
            : Refusal(LoginCodeRequestStatus.HourlySmsLimitReached, hourWait!.Value, phone);
    }

    private static Screening Refused(LoginCodeRequestStatus status, TimeSpan wait, PhoneNumber phone)
        => new(Refusal(status, wait, phone), 0);

    private static LoginCodeRequest Refusal(LoginCodeRequestStatus status, TimeSpan wait, PhoneNumber phone)
        => new(status, RetryAfter.Seconds(wait), phone.Masked);
}
