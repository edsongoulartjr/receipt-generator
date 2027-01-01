using System.Globalization;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Infrastructure.Pdf;

/// <summary>
/// Quem aparece no topo do recibo: a organização do motorista ou, se ele for independente,
/// o próprio motorista. Nunca usa dados de uma organização à qual ele não pertence.
/// </summary>
public sealed record ReceiptIssuerHeader(
    string Title,
    string? Subtitle,
    string? ContactLine,
    string? Email,
    string? City,
    string? LogoResource)
{
    private static readonly CultureInfo Brazil = new("pt-BR");

    public static ReceiptIssuerHeader From(Receipt receipt)
    {
        var organization = receipt.User?.Organization;
        if (organization is not null)
        {
            var contact = Join(
                organization.TaxId is null ? null : $"CNPJ {organization.TaxId}",
                organization.Phone);

            return new ReceiptIssuerHeader(
                organization.Name,
                organization.LegalName,
                contact,
                organization.Email,
                organization.City,
                organization.LogoResource);
        }

        var name = FirstNonBlank(receipt.DriverName, receipt.IssuerName, receipt.User?.FullName) ?? "Recibo";
        return new ReceiptIssuerHeader(
            name,
            Subtitle: null,
            ContactLine: FirstNonBlank(receipt.IssuerPhone, receipt.User?.Phone),
            Email: FirstNonBlank(receipt.IssuerEmail, receipt.User?.Email),
            City: null,
            LogoResource: null);
    }

    /// <summary>"Jundiaí, 20 de dezembro de 2026." ou, sem cidade, "20 de dezembro de 2026."</summary>
    public static string FormatDateLine(string? city, DateTime date)
    {
        var text = $"{date:dd} de {date.ToString("MMMM", Brazil)} de {date:yyyy}.";
        return string.IsNullOrWhiteSpace(city) ? text : $"{city}, {text}";
    }

    private static string? Join(params string?[] parts)
    {
        var present = parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
        return present.Length == 0 ? null : string.Join("  ·  ", present);
    }

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
