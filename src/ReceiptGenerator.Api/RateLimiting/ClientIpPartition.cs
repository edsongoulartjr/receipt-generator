using System.Net;
using System.Net.Sockets;

namespace ReceiptGenerator.Api.RateLimiting;

/// <summary>
/// Identifica o cliente para limitar requisições por IP atrás do proxy do Render.
/// </summary>
public static class ClientIpPartition
{
    /// <summary>
    /// Definido pelo Cloudflare, que fica na frente do Render e recusa requisições em que o
    /// próprio cliente envia este cabeçalho. X-Forwarded-For não serve: aceita valores forjados.
    /// </summary>
    public const string ClientIpHeader = "CF-Connecting-IP";

    private const int Ipv6PrefixBytes = 8;

    public static string GetKey(HttpContext context)
    {
        var address = IPAddress.TryParse(context.Request.Headers[ClientIpHeader].ToString(), out var clientIp)
            ? clientIp
            : context.Connection.RemoteIpAddress;

        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Ipv6Prefix(address)
            : address.ToString();
    }

    // Um único cliente IPv6 costuma receber um /64 inteiro; sem agrupar, bastaria trocar de endereço
    private static string Ipv6Prefix(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, Ipv6PrefixBytes, bytes.Length - Ipv6PrefixBytes);
        return $"{new IPAddress(bytes)}/64";
    }
}
