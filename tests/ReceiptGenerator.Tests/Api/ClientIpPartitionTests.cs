using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using ReceiptGenerator.Api.RateLimiting;

namespace ReceiptGenerator.Tests.Api;

public sealed class ClientIpPartitionTests
{
    [Theory]
    [InlineData("203.0.113.1", "203.0.113.1")]
    [InlineData("::ffff:203.0.113.1", "203.0.113.1")]
    [InlineData("2001:db8:1:2:aaaa::1", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:bbbb::9", "2001:db8:1:2::/64")]
    [InlineData("", "10.0.0.1")]
    [InlineData("invalido", "10.0.0.1")]
    public void Usa_ip_do_cabecalho_ou_da_conexao(string header, string expected)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        context.Request.Headers[ClientIpPartition.ClientIpHeader] = header;

        ClientIpPartition.GetKey(context).Should().Be(expected);
    }

    [Fact]
    public void Sem_nenhum_ip_usa_chave_unica()
    {
        ClientIpPartition.GetKey(new DefaultHttpContext()).Should().Be("unknown");
    }
}
