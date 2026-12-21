using System.Globalization;

namespace ReceiptGenerator.Domain.Time;

/// <summary>
/// Horário de Brasília para datas de calendário (dia, mês e ano de emissão).
/// As datas são gravadas em UTC; o servidor (Render) roda em UTC. Sem a conversão,
/// um recibo emitido depois das 21h sai com a data do dia seguinte.
/// </summary>
public static class BrazilTime
{
    /// <summary>Identificador IANA, também usado no SQL (AT TIME ZONE).</summary>
    public const string TimeZoneId = "America/Sao_Paulo";

    public static TimeZoneInfo Zone { get; } = ResolveZone();

    /// <summary>Converte um instante UTC (Kind Utc ou Unspecified) para o horário de Brasília.</summary>
    public static DateTime FromUtc(DateTime utc)
    {
        var asUtc = utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(asUtc, Zone), DateTimeKind.Unspecified);
    }

    /// <summary>Intervalo [início, fim) em UTC de um mês do calendário de Brasília.</summary>
    public static (DateTime StartUtc, DateTime EndUtc) MonthRangeUtc(int year, int month)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, 12);
        var start = new DateTime(ValidYear(year), month, 1);
        return (ToUtc(start), ToUtc(start.AddMonths(1)));
    }

    /// <summary>Intervalo [início, fim) em UTC de um ano do calendário de Brasília.</summary>
    public static (DateTime StartUtc, DateTime EndUtc) YearRangeUtc(int year)
    {
        var start = new DateTime(ValidYear(year), 1, 1);
        return (ToUtc(start), ToUtc(start.AddYears(1)));
    }

    /// <summary>
    /// Hora de relógio (início/fim do serviço). O front grava "14:30" como 1970-01-01T14:30:00Z,
    /// sem fuso: deve ser exibida exatamente como foi gravada, nunca convertida.
    /// </summary>
    public static string FormatWallClock(DateTime value) => value.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static DateTime ToUtc(DateTime brasilia) =>
        DateTime.SpecifyKind(
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(brasilia, DateTimeKind.Unspecified), Zone),
            DateTimeKind.Utc);

    private static int ValidYear(int year)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9998);
        return year;
    }

    private static TimeZoneInfo ResolveZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Imagem sem tzdata: o Brasil não tem horário de verão desde 2019, então UTC-3 fixo é equivalente.
            return TimeZoneInfo.CreateCustomTimeZone(TimeZoneId, TimeSpan.FromHours(-3), "Brasília", "Brasília");
        }
    }
}
