namespace Zelafy.TestSupport;

/// <summary>
/// Chaves FICTÍCIAS para os testes: bytes previsíveis em base64, o bastante para passar na validação (pelo menos
/// 32 bytes) e inúteis como segredo. Nenhuma chave de verdade entra no repositório.
/// </summary>
public static class TestKeys
{
    public const int Length = 48;

    public static string Base64(byte first, int length = Length)
        => Convert.ToBase64String([.. Enumerable.Range(0, length).Select(index => unchecked((byte)(first + index)))]);

    public static string JwtSigningKey => Base64(1);

    public static string AnotherJwtSigningKey => Base64(101);

    public static string OtpHashKey => Base64(51);

    public static string AnotherOtpHashKey => Base64(151);
}
