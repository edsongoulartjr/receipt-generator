using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using ReceiptGenerator.Application.Interfaces;

namespace ReceiptGenerator.Tests.Api;

public sealed class AuthRateLimitTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder =>
        {
            builder.UseSetting("JwtSettings:Secret", "test-secret-with-at-least-32-characters!");
            // Serviço falso devolve null: toda tentativa permitida vira 401, sem tocar no banco
            builder.ConfigureTestServices(services => services.AddScoped(_ => Substitute.For<IAuthService>()));
        });

    [Theory]
    [InlineData("login", 5)]
    [InlineData("refresh", 30)]
    public async Task Limite_de_um_ip_nao_bloqueia_outro(string endpoint, int limit)
    {
        using var client = _factory.CreateClient();

        for (var i = 0; i < limit; i++)
        {
            (await PostAsync(client, endpoint, "203.0.113.1")).Should().Be(HttpStatusCode.Unauthorized);
        }

        (await PostAsync(client, endpoint, "203.0.113.1")).Should().Be(HttpStatusCode.TooManyRequests);
        (await PostAsync(client, endpoint, "203.0.113.2")).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task X_Forwarded_For_forjado_nao_contorna_o_limite()
    {
        using var client = _factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            await PostAsync(client, "login", "203.0.113.1", forwardedFor: $"198.51.100.{i}");
        }

        (await PostAsync(client, "login", "203.0.113.1", forwardedFor: "198.51.100.99"))
            .Should().Be(HttpStatusCode.TooManyRequests);
    }

    public void Dispose() => _factory.Dispose();

    private static async Task<HttpStatusCode> PostAsync(
        HttpClient client, string endpoint, string clientIp, string? forwardedFor = null)
    {
        object body = endpoint == "login"
            ? new { username = "motorista", password = "senha-qualquer" }
            : new { refreshToken = "token-qualquer" };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/{endpoint}")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("CF-Connecting-IP", clientIp);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
