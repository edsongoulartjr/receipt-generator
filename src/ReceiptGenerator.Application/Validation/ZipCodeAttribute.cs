using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace ReceiptGenerator.Application.Validation;

/// <summary>
/// Valida um CEP no formato 00000-000 ou 00000000. Vazio é aceito (campo opcional);
/// espaços nas pontas são ignorados, porque a entidade faz Trim.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed partial class ZipCodeAttribute : ValidationAttribute
{
    public ZipCodeAttribute() : base("CEP inválido. Use o formato 00000-000.") { }

    public override bool IsValid(object? value)
    {
        if (value is null) return true;
        if (value is not string text) return false;

        var trimmed = text.Trim();
        return trimmed.Length == 0 || ZipCodeRegex().IsMatch(trimmed);
    }

    [GeneratedRegex(@"^\d{5}-?\d{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex ZipCodeRegex();
}
