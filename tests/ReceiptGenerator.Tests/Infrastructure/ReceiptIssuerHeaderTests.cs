using System.Reflection;
using AwesomeAssertions;
using ReceiptGenerator.Domain.Entities;
using ReceiptGenerator.Infrastructure.Pdf;

namespace ReceiptGenerator.Tests.Infrastructure;

public sealed class ReceiptIssuerHeaderTests
{
    private static void Set(object target, string property, object? value) =>
        target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)!.SetValue(target, value);

    private static Receipt ReceiptFor(Organization? organization)
    {
        var user = new User("motorista", "hash", UserRole.Driver, "Maria Motorista");
        if (organization is not null)
        {
            Set(user, nameof(User.Organization), organization);
        }

        var receipt = new Receipt(null, 1, "Corrida", 50m,
            issuerName: "Maria Motorista", issuerPhone: "(11) 91234-5678", issuerEmail: "maria@exemplo.com",
            driverName: "Maria Motorista");
        Set(receipt, nameof(Receipt.User), user);
        return receipt;
    }

    [Fact(DisplayName = "Motorista de organização: cabeçalho com os dados da organização")]
    public void From_OrganizationMember_UsesOrganization()
    {
        var org = new Organization("COOPERTÁXI JUNDIAÍ", "Cooperativa de Trabalho dos Taxistas", "44.327.517/0001-65",
            "(11) 4000-0000", "contato@coop.com", "Jundiaí", "coopertaxi-logo.png");

        var header = ReceiptIssuerHeader.From(ReceiptFor(org));

        header.Title.Should().Be("COOPERTÁXI JUNDIAÍ");
        header.Subtitle.Should().Be("Cooperativa de Trabalho dos Taxistas");
        header.ContactLine.Should().Be("CNPJ 44.327.517/0001-65  ·  (11) 4000-0000");
        header.Email.Should().Be("contato@coop.com");
        header.City.Should().Be("Jundiaí");
        header.LogoResource.Should().Be("coopertaxi-logo.png");
    }

    [Fact(DisplayName = "Motorista independente: cabeçalho em nome próprio, sem CNPJ nem logo de terceiros")]
    public void From_IndependentDriver_UsesDriverData()
    {
        var header = ReceiptIssuerHeader.From(ReceiptFor(null));

        header.Title.Should().Be("Maria Motorista");
        header.Subtitle.Should().BeNull();
        header.ContactLine.Should().Be("(11) 91234-5678");
        header.Email.Should().Be("maria@exemplo.com");
        header.City.Should().BeNull();
        header.LogoResource.Should().BeNull();
    }

    [Fact(DisplayName = "Organização sem CNPJ nem telefone não gera linha de contato vazia")]
    public void From_OrganizationWithoutContact_OmitsContactLine()
    {
        var org = new Organization("Táxis Unidos", null, null, null, null, null, null);

        var header = ReceiptIssuerHeader.From(ReceiptFor(org));

        header.ContactLine.Should().BeNull();
        header.Email.Should().BeNull();
    }

    [Fact(DisplayName = "Organização só com CNPJ")]
    public void From_OrganizationWithOnlyTaxId()
    {
        var org = new Organization("Táxis Unidos", null, "12.345.678/0001-90", null, null, null, null);

        ReceiptIssuerHeader.From(ReceiptFor(org)).ContactLine.Should().Be("CNPJ 12.345.678/0001-90");
    }

    [Fact(DisplayName = "Data por extenso inclui a cidade só quando existe")]
    public void DateLine_IncludesCityWhenPresent()
    {
        var date = new DateTime(2026, 12, 20, 23, 18, 0);

        ReceiptIssuerHeader.FormatDateLine("Jundiaí", date).Should().Be("Jundiaí, 20 de dezembro de 2026.");
        ReceiptIssuerHeader.FormatDateLine(null, date).Should().Be("20 de dezembro de 2026.");
    }
}
