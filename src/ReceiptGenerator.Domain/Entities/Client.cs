namespace ReceiptGenerator.Domain.Entities;

public sealed class Client
{
    private Client()
    {
        Name = string.Empty;
        Address = string.Empty;
        TaxId = string.Empty;
    }

    public Client(string name, string address, string taxId, int userId,
        string? zipCode = null, string? street = null, string? number = null,
        string? complement = null, string? neighborhood = null, string? city = null, string? state = null)
    {
        Name = string.Empty;
        Address = string.Empty;
        TaxId = string.Empty;
        Rename(name);
        ChangeAddress(address);
        ChangeTaxId(taxId);
        UserId = userId > 0 ? userId : throw new ArgumentOutOfRangeException(nameof(userId));
        ZipCode = NormalizeZipCode(zipCode);
        Street = Trim(street);
        Number = Trim(number);
        Complement = Trim(complement);
        Neighborhood = Trim(neighborhood);
        City = Trim(city);
        State = Trim(state)?.ToUpperInvariant();
    }

    public int Id { get; private set; }
    public string Name { get; private set; }
    public string Address { get; private set; }
    public string TaxId { get; private set; }
    public string? ZipCode { get; private set; }
    public string? Street { get; private set; }
    public string? Number { get; private set; }
    public string? Complement { get; private set; }
    public string? Neighborhood { get; private set; }
    public string? City { get; private set; }
    public string? State { get; private set; }
    public int UserId { get; private set; }
    public User? User { get; private set; }

    public void Update(string name, string address, string taxId,
        string? zipCode = null, string? street = null, string? number = null,
        string? complement = null, string? neighborhood = null, string? city = null, string? state = null)
    {
        Rename(name);
        ChangeAddress(address);
        ChangeTaxId(taxId);
        ZipCode = NormalizeZipCode(zipCode);
        Street = Trim(street);
        Number = Trim(number);
        Complement = Trim(complement);
        Neighborhood = Trim(neighborhood);
        City = Trim(city);
        State = Trim(state)?.ToUpperInvariant();
    }

    private void Rename(string name) => Name = Required(name, nameof(name), 200);
    private void ChangeAddress(string address) => Address = Optional(address, nameof(address), 500);
    private void ChangeTaxId(string taxId) => TaxId = Optional(taxId, nameof(taxId), 50);

    private static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // CEP com 8 dígitos (com ou sem hífen) é gravado sempre como 00000-000.
    // Outros formatos são barrados na API e ficam como vieram.
    private static string? NormalizeZipCode(string? value)
    {
        var trimmed = Trim(value);
        if (trimmed is null) return null;
        var digits = trimmed.Replace("-", string.Empty);
        return digits.Length == 8 && digits.All(char.IsAsciiDigit)
            ? $"{digits[..5]}-{digits[5..]}"
            : trimmed;
    }

    private static string Required(string value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{fieldName} is required.", fieldName);

        value = value.Trim();
        return value.Length > maxLength
            ? throw new ArgumentException($"{fieldName} must have at most {maxLength} characters.", fieldName)
            : value;
    }

    private static string Optional(string value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        value = value.Trim();
        return value.Length > maxLength
            ? throw new ArgumentException($"{fieldName} must have at most {maxLength} characters.", fieldName)
            : value;
    }
}
