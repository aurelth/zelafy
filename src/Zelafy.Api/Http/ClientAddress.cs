using System.Net;
using System.Net.Sockets;

namespace Zelafy.Api.Http;

/// <summary>
/// Quem é "o cliente" para efeito de limite de pedidos: o endereço que a API enxerga depois do
/// <c>UseForwardedHeaders</c> (o IP real, quando os proxies de confiança foram descontados). O endereço vira uma
/// chave de texto; o texto nunca vai para o log (um IP é dado pessoal).
/// </summary>
internal static class ClientAddress
{
    /// <summary>A chave de quem chega sem endereço (só acontece em servidor de teste; no Kestrel o endereço sempre existe).</summary>
    public const string Unknown = "unknown";

    // Um assinante IPv6 recebe uma faixa inteira (um /64, pelo menos): limitar o endereço exato deixaria quem
    // controla uma faixa trocar de endereço a cada pedido.
    private const int Ipv6NetworkBytes = 8;

    private const int Ipv6Bytes = 16;

    public static string KeyOf(IPAddress? address)
    {
        if (address is null)
        {
            return Unknown;
        }

        // Um cliente IPv4 que chega por um soquete IPv6 aparece como ::ffff:a.b.c.d e é o mesmo cliente do a.b.c.d.
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        Span<byte> bytes = stackalloc byte[Ipv6Bytes];
        address.TryWriteBytes(bytes, out _);
        bytes[Ipv6NetworkBytes..].Clear();

        return string.Concat(new IPAddress(bytes).ToString(), "/64");
    }
}
