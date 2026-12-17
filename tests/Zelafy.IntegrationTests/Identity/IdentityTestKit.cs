using System.Collections.Concurrent;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// Um remetente que não manda nada: guarda o código de cada celular para o teste "ler o SMS", e pode ser mandado
/// falhar para um celular específico. É de um host só, por isso os testes usam celulares novos e não se misturam.
/// </summary>
internal sealed class CapturingOtpSender : IOtpSender
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _codes = new();
    private readonly ConcurrentDictionary<string, bool> _failing = new();
    private int _inFlight;
    private int _mostAtOnce;
    private int _total;

    /// <summary>Quanto cada envio demora: os testes de corrida o usam para os pedidos se sobreporem de verdade.</summary>
    public TimeSpan Delay { get; set; }

    /// <summary>Quantos envios deram certo, de todos os celulares.</summary>
    public int Total => Volatile.Read(ref _total);

    /// <summary>O maior número de envios em andamento ao mesmo tempo: a trava global do envio o mantém em 1.</summary>
    public int MostAtOnce => Volatile.Read(ref _mostAtOnce);

    public void FailFor(string e164) => _failing[e164] = true;

    public int SentTo(string e164) => _codes.TryGetValue(e164, out var queue) ? queue.Count : 0;

    /// <summary>O último código enviado ao celular.</summary>
    public string LastCodeFor(string e164) => _codes[e164].Last();

    public async Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        var now = Interlocked.Increment(ref _inFlight);
        RaiseMostAtOnce(now);
        try
        {
            if (Delay > TimeSpan.Zero)
            {
                await Task.Delay(Delay, cancellationToken);
            }

            if (_failing.ContainsKey(phone.E164))
            {
                return Result.Failure(IdentityErrors.OtpSendFailed);
            }

            _codes.GetOrAdd(phone.E164, _ => new ConcurrentQueue<string>()).Enqueue(code);
            Interlocked.Increment(ref _total);
            return Result.Success();
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private void RaiseMostAtOnce(int candidate)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref _mostAtOnce);
        }
        while (candidate > seen && Interlocked.CompareExchange(ref _mostAtOnce, candidate, seen) != seen);
    }
}

/// <summary>
/// O envio dos avisos de mentira: guarda cada SMS (celular e texto) e pode ser mandado falhar nas próximas vezes. É de um
/// host só, por isso os testes usam celulares novos e não se misturam.
/// </summary>
internal sealed class CapturingTextSender : ITextSender
{
    private readonly ConcurrentQueue<(string E164, string Text)> _sent = new();
    private int _failuresLeft;
    private int _attempts;

    /// <summary>Os SMS que o provedor aceitou, na ordem.</summary>
    public IReadOnlyList<(string E164, string Text)> Sent => [.. _sent];

    /// <summary>Quantas vezes o envio foi chamado, as que falharam inclusive.</summary>
    public int Attempts => Volatile.Read(ref _attempts);

    /// <summary>Os textos aceitos para um celular.</summary>
    public IReadOnlyList<string> TextsTo(string e164) => [.. _sent.Where(sms => sms.E164 == e164).Select(sms => sms.Text)];

    /// <summary>Os próximos envios, de qualquer celular, falham (o de teste que usa isto não divide o host com outro).</summary>
    public void FailNext(int times) => Volatile.Write(ref _failuresLeft, times);

    public Task<Result> Send(PhoneNumber phone, string text, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _attempts);

        int left;
        do
        {
            left = Volatile.Read(ref _failuresLeft);
        }
        while (left > 0 && Interlocked.CompareExchange(ref _failuresLeft, left - 1, left) != left);

        if (left > 0)
        {
            return Task.FromResult(Result.Failure(IdentityErrors.TextSendFailed));
        }

        _sent.Enqueue((phone.E164, text));
        return Task.FromResult(Result.Success());
    }
}

/// <summary>Celulares de teste: válidos, fictícios e diferentes a cada chamada, para os testes não se enxergarem.</summary>
internal static class TestPhones
{
    public static (string Formatted, string E164) New()
    {
        var digits = Random.Shared.NextInt64(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return ($"(47) 9{digits[..4]}-{digits[4..]}", $"+55479{digits}");
    }
}
