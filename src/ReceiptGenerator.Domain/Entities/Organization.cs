namespace ReceiptGenerator.Domain.Entities;

/// <summary>
/// Quem aparece no cabeçalho do recibo (ex.: uma cooperativa). Motoristas sem organização
/// são independentes e emitem recibos em nome próprio.
/// </summary>
public sealed class Organization
{
    private Organization()
    {
        Name = string.Empty;
    }

    public Organization(
        string name,
        string? legalName,
        string? taxId,
        string? phone,
        string? email,
        string? city,
        string? logoResource)
    {
        Name = Required(name, nameof(name), 200);
        LegalName = Optional(legalName, nameof(legalName), 300);
        TaxId = Optional(taxId, nameof(taxId), 50);
        Phone = Optional(phone, nameof(phone), 50);
        Email = Optional(email, nameof(email), 200);
        City = Optional(city, nameof(city), 100);
        LogoResource = Optional(logoResource, nameof(logoResource), 100);
    }

    public int Id { get; private set; }
    public string Name { get; private set; }
    public string? LegalName { get; private set; }
    public string? TaxId { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? City { get; private set; }

    /// <summary>Nome do logo embutido no gerador de PDF; nulo = sem logo.</summary>
    public string? LogoResource { get; private set; }

    private static string Required(string value, string fieldName, int maxLength) =>
        Optional(value, fieldName, maxLength)
        ?? throw new ArgumentException($"{fieldName} is required.", fieldName);

    private static string? Optional(string? value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        return value.Length > maxLength
            ? throw new ArgumentException($"{fieldName} must have at most {maxLength} characters.", fieldName)
            : value;
    }
}
