using AwesomeAssertions;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Tests.Domain;

public sealed class OrganizationTests
{
    private static Organization Coop() =>
        new("  COOPERTÁXI JUNDIAÍ ", "Cooperativa de Trabalho", "44.327.517/0001-65", "(11) 0000-0000",
            "contato@exemplo.com", "Jundiaí", "coopertaxi-logo.png");

    [Fact(DisplayName = "Organização guarda os dados de identificação sem espaços nas pontas")]
    public void Constructor_TrimsFields()
    {
        var org = Coop();

        org.Name.Should().Be("COOPERTÁXI JUNDIAÍ");
        org.LegalName.Should().Be("Cooperativa de Trabalho");
        org.TaxId.Should().Be("44.327.517/0001-65");
        org.City.Should().Be("Jundiaí");
        org.LogoResource.Should().Be("coopertaxi-logo.png");
    }

    [Theory(DisplayName = "Nome é obrigatório")]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WithoutName_Throws(string name)
    {
        var act = () => new Organization(name, null, null, null, null, null, null);

        act.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Campos opcionais vazios viram nulos")]
    public void Constructor_BlankOptionalFields_BecomeNull()
    {
        var org = new Organization("Táxi Independente", " ", "", null, " ", "", null);

        org.LegalName.Should().BeNull();
        org.TaxId.Should().BeNull();
        org.Email.Should().BeNull();
        org.City.Should().BeNull();
        org.LogoResource.Should().BeNull();
    }

    [Fact(DisplayName = "Nome com mais de 200 caracteres é rejeitado")]
    public void Constructor_NameTooLong_Throws()
    {
        var act = () => new Organization(new string('x', 201), null, null, null, null, null, null);

        act.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Usuário começa sem organização (motorista independente)")]
    public void User_StartsWithoutOrganization()
    {
        new User("motorista", "hash").OrganizationId.Should().BeNull();
    }

    [Fact(DisplayName = "Usuário pode ser vinculado e desvinculado de uma organização")]
    public void User_AssignOrganization()
    {
        var user = new User("motorista", "hash");

        user.AssignOrganization(7);
        user.OrganizationId.Should().Be(7);

        user.AssignOrganization(null);
        user.OrganizationId.Should().BeNull();
    }

    [Theory(DisplayName = "Id de organização inválido é rejeitado")]
    [InlineData(0)]
    [InlineData(-1)]
    public void User_AssignOrganization_InvalidId_Throws(int id)
    {
        var act = () => new User("motorista", "hash").AssignOrganization(id);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
