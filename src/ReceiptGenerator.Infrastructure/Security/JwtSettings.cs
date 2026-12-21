using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ReceiptGenerator.Infrastructure.Security;

/// <summary>
/// Configuração do JWT, compartilhada pela emissão (<see cref="JwtTokenGenerator"/>)
/// e pela validação (Program.cs), para que as duas pontas nunca divirjam.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";
    public const string DefaultIssuer = "receipt-generator-api";
    public const string DefaultAudience = "receipt-generator-web";
    public const int MinimumSecretBytes = 32; // HS256 exige chave de pelo menos 256 bits
    public const int DefaultAccessTokenExpiryMinutes = 15;

    /// <summary>Tolerância de relógio entre servidores. O padrão da biblioteca é 5 min.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    private readonly byte[] _key;

    private JwtSettings(byte[] key, string issuer, string audience, int accessTokenExpiryMinutes)
    {
        _key = key;
        Issuer = issuer;
        Audience = audience;
        AccessTokenExpiryMinutes = accessTokenExpiryMinutes;
    }

    public string Issuer { get; }
    public string Audience { get; }
    public int AccessTokenExpiryMinutes { get; }
    public SymmetricSecurityKey SigningKey => new(_key);

    /// <summary>Lê e valida a seção JwtSettings. Lança exceção para impedir a API de subir mal configurada.</summary>
    public static JwtSettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var secret = section["Secret"];
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException($"{SectionName}:Secret is not configured.");

        var key = Encoding.UTF8.GetBytes(secret);
        if (key.Length < MinimumSecretBytes)
            throw new InvalidOperationException(
                $"{SectionName}:Secret must be at least {MinimumSecretBytes} bytes long (got {key.Length}).");

        var expiry = int.TryParse(section["AccessTokenExpiryMinutes"], out var minutes) && minutes > 0
            ? minutes
            : DefaultAccessTokenExpiryMinutes;

        return new JwtSettings(
            key,
            NonEmpty(section["Issuer"]) ?? DefaultIssuer,
            NonEmpty(section["Audience"]) ?? DefaultAudience,
            expiry);
    }

    public TokenValidationParameters CreateValidationParameters() => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = SigningKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        RequireSignedTokens = true,

        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,

        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = ClockSkew,

        NameClaimType = ClaimTypes.Name,
        RoleClaimType = ClaimTypes.Role
    };

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
