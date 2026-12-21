using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ReceiptGenerator.Domain.Entities;
using ReceiptGenerator.Infrastructure.Security;

namespace ReceiptGenerator.Tests.Infrastructure;

public sealed class JwtSecurityTests
{
    private const string Secret = "unit-test-secret-with-more-than-32-bytes-0123456789";

    private static JwtSettings Settings(string? secret = Secret, string? issuer = null, string? audience = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["JwtSettings:Secret"] = secret,
            ["JwtSettings:AccessTokenExpiryMinutes"] = "60",
            ["JwtSettings:Issuer"] = issuer,
            ["JwtSettings:Audience"] = audience
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return JwtSettings.FromConfiguration(config);
    }

    private static User CreateUser() => new("maria", "hash", UserRole.Driver, "Maria Souza");

    private static async Task<TokenValidationResult> ValidateAsync(string token, JwtSettings settings) =>
        // MapInboundClaims = true é o padrão do JwtBearer (converte unique_name → ClaimTypes.Name)
        await new JsonWebTokenHandler { MapInboundClaims = true }
            .ValidateTokenAsync(token, settings.CreateValidationParameters());

    /// <summary>Cria um token assinado com a mesma chave, mas com campos controlados pelo teste.</summary>
    private static string ForgeToken(
        string? issuer = JwtSettings.DefaultIssuer,
        string? audience = JwtSettings.DefaultAudience,
        DateTime? expires = null,
        string secret = Secret)
    {
        var now = DateTime.UtcNow;
        var exp = expires ?? now.AddMinutes(10);
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(ClaimTypes.Name, "maria")]),
            Issuer = issuer,
            Audience = audience,
            NotBefore = exp < now ? exp.AddMinutes(-10) : now,
            IssuedAt = exp < now ? exp.AddMinutes(-10) : now,
            Expires = exp,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    // -----------------------------------------------------------------------
    // Configuração
    // -----------------------------------------------------------------------

    [Fact(DisplayName = "Usa issuer e audience padrão quando não configurados")]
    public void FromConfiguration_UsesDefaultIssuerAndAudience()
    {
        var settings = Settings();

        settings.Issuer.Should().Be(JwtSettings.DefaultIssuer);
        settings.Audience.Should().Be(JwtSettings.DefaultAudience);
    }

    [Fact(DisplayName = "Respeita issuer e audience configurados")]
    public void FromConfiguration_UsesConfiguredIssuerAndAudience()
    {
        var settings = Settings(issuer: "meu-issuer", audience: "minha-audience");

        settings.Issuer.Should().Be("meu-issuer");
        settings.Audience.Should().Be("minha-audience");
    }

    [Fact(DisplayName = "Falha na inicialização sem secret")]
    public void FromConfiguration_WithoutSecret_Throws()
    {
        var act = () => Settings(secret: null);

        act.Should().Throw<InvalidOperationException>().WithMessage("*JwtSettings:Secret*");
    }

    [Fact(DisplayName = "Falha na inicialização com secret menor que 32 bytes")]
    public void FromConfiguration_WithShortSecret_Throws()
    {
        var act = () => Settings(secret: "curto-demais");

        act.Should().Throw<InvalidOperationException>().WithMessage("*32*");
    }

    [Fact(DisplayName = "Parâmetros de validação exigem issuer, audience, expiração e HS256")]
    public void CreateValidationParameters_IsStrict()
    {
        var p = Settings().CreateValidationParameters();

        p.ValidateIssuer.Should().BeTrue();
        p.ValidateAudience.Should().BeTrue();
        p.ValidateLifetime.Should().BeTrue();
        p.ValidateIssuerSigningKey.Should().BeTrue();
        p.RequireExpirationTime.Should().BeTrue();
        p.RequireSignedTokens.Should().BeTrue();
        p.ValidAlgorithms.Should().BeEquivalentTo([SecurityAlgorithms.HmacSha256]);
        p.ClockSkew.Should().BeLessThanOrEqualTo(TimeSpan.FromMinutes(1));
        p.NameClaimType.Should().Be(ClaimTypes.Name);
        p.RoleClaimType.Should().Be(ClaimTypes.Role);
    }

    // -----------------------------------------------------------------------
    // Emissão + validação
    // -----------------------------------------------------------------------

    [Fact(DisplayName = "Token emitido pelo gerador é aceito e traz iss, aud e claims")]
    public async Task GeneratedToken_IsAccepted()
    {
        var settings = Settings();
        var token = new JwtTokenGenerator(settings).Generate(CreateUser());

        var result = await ValidateAsync(token, settings);

        result.IsValid.Should().BeTrue(result.Exception?.Message);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        jwt.Issuer.Should().Be(JwtSettings.DefaultIssuer);
        jwt.Audiences.Should().ContainSingle().Which.Should().Be(JwtSettings.DefaultAudience);
        jwt.Header.Alg.Should().Be(SecurityAlgorithms.HmacSha256);
        result.ClaimsIdentity.Name.Should().Be("maria");
        result.ClaimsIdentity.HasClaim(ClaimTypes.Role, UserRole.Driver).Should().BeTrue();
    }

    [Fact(DisplayName = "Token com a validade configurada")]
    public void GeneratedToken_UsesConfiguredExpiry()
    {
        var token = new JwtTokenGenerator(Settings()).Generate(CreateUser());

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        jwt.ValidTo.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(60), TimeSpan.FromSeconds(30));
    }

    [Fact(DisplayName = "Rejeita token sem issuer e audience (formato antigo)")]
    public async Task Rejects_TokenWithoutIssuerAndAudience()
    {
        var result = await ValidateAsync(ForgeToken(issuer: null, audience: null), Settings());

        result.IsValid.Should().BeFalse();
    }

    [Fact(DisplayName = "Rejeita token de outro issuer")]
    public async Task Rejects_WrongIssuer()
    {
        var result = await ValidateAsync(ForgeToken(issuer: "outro-sistema"), Settings());

        result.IsValid.Should().BeFalse();
        result.Exception.Should().BeOfType<SecurityTokenInvalidIssuerException>();
    }

    [Fact(DisplayName = "Rejeita token para outra audience")]
    public async Task Rejects_WrongAudience()
    {
        var result = await ValidateAsync(ForgeToken(audience: "outro-app"), Settings());

        result.IsValid.Should().BeFalse();
        result.Exception.Should().BeOfType<SecurityTokenInvalidAudienceException>();
    }

    [Fact(DisplayName = "Rejeita token expirado há mais de 1 minuto")]
    public async Task Rejects_ExpiredToken()
    {
        var result = await ValidateAsync(ForgeToken(expires: DateTime.UtcNow.AddMinutes(-2)), Settings());

        result.IsValid.Should().BeFalse();
        result.Exception.Should().BeOfType<SecurityTokenExpiredException>();
    }

    [Fact(DisplayName = "Rejeita token assinado com outra chave")]
    public async Task Rejects_WrongSigningKey()
    {
        var token = ForgeToken(secret: "outra-chave-qualquer-com-mais-de-32-bytes-abcdef");

        var result = await ValidateAsync(token, Settings());

        result.IsValid.Should().BeFalse();
    }

    [Fact(DisplayName = "Rejeita token sem assinatura (alg: none)")]
    public async Task Rejects_UnsignedToken()
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(ClaimTypes.Name, "maria")]),
            Issuer = JwtSettings.DefaultIssuer,
            Audience = JwtSettings.DefaultAudience,
            Expires = DateTime.UtcNow.AddMinutes(10)
        };
        var unsigned = new JsonWebTokenHandler().CreateToken(descriptor);

        var result = await ValidateAsync(unsigned, Settings());

        result.IsValid.Should().BeFalse();
    }

    [Theory(DisplayName = "AccessTokenLifetime segue a configuração e bate com o exp do token")]
    [InlineData("15", 15)]
    [InlineData("60", 60)]
    [InlineData(null, JwtSettings.DefaultAccessTokenExpiryMinutes)]
    [InlineData("0", JwtSettings.DefaultAccessTokenExpiryMinutes)]
    public void AccessTokenLifetime_MatchesConfigurationAndToken(string? configured, int expectedMinutes)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JwtSettings:Secret"] = Secret,
            ["JwtSettings:AccessTokenExpiryMinutes"] = configured
        }).Build();
        var generator = new JwtTokenGenerator(JwtSettings.FromConfiguration(config));

        generator.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(expectedMinutes));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(generator.Generate(CreateUser()));
        jwt.ValidTo.Should().BeCloseTo(DateTime.UtcNow.Add(generator.AccessTokenLifetime), TimeSpan.FromSeconds(30));
    }
}
