using AwesomeAssertions;
using ReceiptGenerator.Domain.Time;

namespace ReceiptGenerator.Tests.Domain;

public sealed class BrazilTimeTests
{
    private static DateTime Utc(int y, int mo, int d, int h = 0, int mi = 0) =>
        new(y, mo, d, h, mi, 0, DateTimeKind.Utc);

    [Fact(DisplayName = "Converte UTC para o horário de Brasília (UTC-3)")]
    public void FromUtc_ConvertsToBrasilia()
    {
        var local = BrazilTime.FromUtc(Utc(2026, 12, 21, 1, 20));

        local.Should().Be(new DateTime(2026, 12, 20, 22, 20, 0));
        local.Kind.Should().Be(DateTimeKind.Unspecified);
    }

    [Fact(DisplayName = "Recibo emitido às 22h de Brasília continua no mesmo dia")]
    public void FromUtc_LateEvening_KeepsBrazilianDay()
    {
        BrazilTime.FromUtc(Utc(2026, 12, 21, 1, 0)).Day.Should().Be(20);
    }

    [Fact(DisplayName = "Virada de mês: 31/12 às 23h de Brasília ainda é dezembro")]
    public void FromUtc_EndOfMonthLateEvening_StaysInMonth()
    {
        var local = BrazilTime.FromUtc(Utc(2027, 1, 1, 2, 0));

        local.Year.Should().Be(2026);
        local.Month.Should().Be(12);
        local.Day.Should().Be(31);
    }

    [Fact(DisplayName = "Data sem Kind é tratada como UTC (como vem do Npgsql)")]
    public void FromUtc_UnspecifiedKind_IsTreatedAsUtc()
    {
        var unspecified = new DateTime(2026, 12, 21, 1, 20, 0, DateTimeKind.Unspecified);

        BrazilTime.FromUtc(unspecified).Should().Be(new DateTime(2026, 12, 20, 22, 20, 0));
    }

    [Fact(DisplayName = "Mês de Brasília em UTC: de 01 03:00Z até 01 do mês seguinte 03:00Z")]
    public void MonthRangeUtc_ReturnsBrasiliaMonthBoundariesInUtc()
    {
        var (start, end) = BrazilTime.MonthRangeUtc(2026, 12);

        start.Should().Be(Utc(2026, 12, 1, 3));
        end.Should().Be(Utc(2027, 1, 1, 3));
        start.Kind.Should().Be(DateTimeKind.Utc);
        end.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact(DisplayName = "Ano de Brasília em UTC")]
    public void YearRangeUtc_ReturnsBrasiliaYearBoundariesInUtc()
    {
        var (start, end) = BrazilTime.YearRangeUtc(2026);

        start.Should().Be(Utc(2026, 1, 1, 3));
        end.Should().Be(Utc(2027, 1, 1, 3));
    }

    [Theory(DisplayName = "Intervalo do mês é fechado no início e aberto no fim")]
    [InlineData(2026, 12, 1, 3, 0, true)]   // 01/12 00:00 em Brasília
    [InlineData(2026, 12, 1, 2, 59, false)] // 30/11 23:59 em Brasília
    [InlineData(2027, 1, 1, 2, 59, true)]   // 31/12 23:59 em Brasília
    [InlineData(2027, 1, 1, 3, 0, false)]   // 01/01 00:00 em Brasília
    public void MonthRangeUtc_Boundaries(int y, int mo, int d, int h, int mi, bool inDecember)
    {
        var (start, end) = BrazilTime.MonthRangeUtc(2026, 12);
        var instant = Utc(y, mo, d, h, mi);

        (instant >= start && instant < end).Should().Be(inDecember);
    }

    [Theory(DisplayName = "Mês ou ano inválido é rejeitado")]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(0, 1)]
    public void MonthRangeUtc_InvalidInput_Throws(int year, int month)
    {
        var act = () => BrazilTime.MonthRangeUtc(year, month);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "Hora de relógio (início/fim) é exibida como foi gravada, sem conversão")]
    public void FormatWallClock_DoesNotConvert()
    {
        // O front grava "14:30" como 1970-01-01T14:30:00Z
        BrazilTime.FormatWallClock(Utc(1970, 1, 1, 14, 30)).Should().Be("14:30");
    }
}
