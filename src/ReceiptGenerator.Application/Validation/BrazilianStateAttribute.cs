using System.ComponentModel.DataAnnotations;

namespace ReceiptGenerator.Application.Validation;

/// <summary>
/// Valida a sigla de uma das 27 unidades federativas, sem diferenciar maiúsculas
/// (a entidade converte para maiúsculas). Vazio é aceito (campo opcional).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class BrazilianStateAttribute : ValidationAttribute
{
    private static readonly HashSet<string> States = new(StringComparer.OrdinalIgnoreCase)
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    };

    public BrazilianStateAttribute() : base("UF inválida. Informe a sigla de um estado brasileiro, como SP.") { }

    public override bool IsValid(object? value)
    {
        if (value is null) return true;
        if (value is not string text) return false;

        var trimmed = text.Trim();
        return trimmed.Length == 0 || States.Contains(trimmed);
    }
}
