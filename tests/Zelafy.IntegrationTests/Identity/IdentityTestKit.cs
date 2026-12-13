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

    public void FailFor(string e164) => _failing[e164] = true;

    public int SentTo(string e164) => _codes.TryGetValue(e164, out var queue) ? queue.Count : 0;

    /// <summary>O último código enviado ao celular.</summary>
    public string LastCodeFor(string e164) => _codes[e164].Last();

    public Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        if (_failing.ContainsKey(phone.E164))
        {
            return Task.FromResult(Result.Failure(IdentityErrors.OtpSendFailed));
        }

        _codes.GetOrAdd(phone.E164, _ => new ConcurrentQueue<string>()).Enqueue(code);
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
