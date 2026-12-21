using System.ComponentModel.DataAnnotations;
using System.Reflection;
using AwesomeAssertions;
using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Validation;

namespace ReceiptGenerator.Tests.Validation;

public sealed class AddressValidationTests
{
    private static T? GetParamAttribute<T>(Type recordType, string paramName) where T : Attribute
    {
        var ctor = recordType.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        return ctor.GetParameters()
            .First(p => string.Equals(p.Name, paramName, StringComparison.OrdinalIgnoreCase))
            .GetCustomAttribute<T>();
    }

    // -----------------------------------------------------------------------
    // ZipCodeAttribute
    // -----------------------------------------------------------------------

    [Theory(DisplayName = "ZipCode aceita CEP com ou sem hífen, vazio e espaços nas pontas (a entidade faz Trim)")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" 01001-000 ")]
    [InlineData("01001-000")]
    [InlineData("01001000")]
    [InlineData("14026-574")]
    public void ZipCode_AcceptsValid(string? value)
    {
        new ZipCodeAttribute().IsValid(value).Should().BeTrue();
    }

    [Theory(DisplayName = "ZipCode rejeita formatos inválidos")]
    [InlineData("abc")]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("01001-00")]
    [InlineData("0100-1000")]
    [InlineData("01001 000")]
    [InlineData("01001.000")]
    public void ZipCode_RejectsInvalid(string value)
    {
        new ZipCodeAttribute().IsValid(value).Should().BeFalse();
    }

    [Fact(DisplayName = "ZipCode tem mensagem de erro em português")]
    public void ZipCode_HasPortugueseMessage()
    {
        new ZipCodeAttribute().FormatErrorMessage("ZipCode").Should().Contain("CEP");
    }

    // -----------------------------------------------------------------------
    // BrazilianStateAttribute
    // -----------------------------------------------------------------------

    public static TheoryData<string> AllStates => new()
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    };

    [Theory(DisplayName = "BrazilianState aceita as 27 UFs")]
    [MemberData(nameof(AllStates))]
    public void BrazilianState_AcceptsAllStates(string uf)
    {
        new BrazilianStateAttribute().IsValid(uf).Should().BeTrue();
    }

    [Theory(DisplayName = "BrazilianState aceita minúsculas e vazio (a entidade normaliza)")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sp")]
    [InlineData("Rj")]
    [InlineData("  ")]
    [InlineData(" SP ")]
    public void BrazilianState_AcceptsLowercaseAndEmpty(string? uf)
    {
        new BrazilianStateAttribute().IsValid(uf).Should().BeTrue();
    }

    [Theory(DisplayName = "BrazilianState rejeita siglas inexistentes")]
    [InlineData("ZZ")]
    [InlineData("XX")]
    [InlineData("S")]
    [InlineData("SPP")]
    [InlineData("1A")]
    public void BrazilianState_RejectsUnknown(string uf)
    {
        new BrazilianStateAttribute().IsValid(uf).Should().BeFalse();
    }

    [Fact(DisplayName = "BrazilianState tem mensagem de erro em português")]
    public void BrazilianState_HasPortugueseMessage()
    {
        new BrazilianStateAttribute().FormatErrorMessage("State").Should().Contain("UF");
    }

    // -----------------------------------------------------------------------
    // Aplicação nos DTOs
    // -----------------------------------------------------------------------

    [Fact(DisplayName = "ClientRequest.ZipCode tem [ZipCode]")]
    public void ClientRequest_ZipCode_HasZipCodeAttribute()
    {
        GetParamAttribute<ZipCodeAttribute>(typeof(ClientRequest), "ZipCode").Should().NotBeNull();
    }

    [Fact(DisplayName = "ClientRequest.State tem [BrazilianState]")]
    public void ClientRequest_State_HasBrazilianStateAttribute()
    {
        GetParamAttribute<BrazilianStateAttribute>(typeof(ClientRequest), "State").Should().NotBeNull();
    }

    [Fact(DisplayName = "Os validadores são ValidationAttribute (o model binding do ASP.NET Core os executa)")]
    public void Validators_AreValidationAttributes()
    {
        typeof(ZipCodeAttribute).Should().BeAssignableTo<ValidationAttribute>();
        typeof(BrazilianStateAttribute).Should().BeAssignableTo<ValidationAttribute>();
    }
}
