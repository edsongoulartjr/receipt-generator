using System.Data;
using System.Data.Common;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ReceiptGenerator.Infrastructure.Persistence;
using ReceiptGenerator.Infrastructure.Persistence.Repositories;

namespace ReceiptGenerator.Tests.Infrastructure;

/// <summary>Confere o SQL do relatório mensal gerado para o PostgreSQL, sem precisar de um banco real.</summary>
public sealed class MonthlySummaryQueryTests
{
    private const string IgnoresCancelled = "\"CancelledAt\" IS NULL";

    [Theory]
    [InlineData(10, null, null, null)]   // motorista, todo o período
    [InlineData(10, 2026, 12, null)]     // motorista, um mês
    [InlineData(10, null, 12, null)]     // só o mês, em qualquer ano
    [InlineData(null, 2026, null, 1)]    // admin da cooperativa
    [InlineData(null, null, null, null)] // admin do sistema, sem filtros
    public async Task Ignores_cancelled_receipts(int? userId, int? year, int? month, int? organizationId)
    {
        var sql = await CaptureSqlAsync(userId, year, month, organizationId);

        sql.Should().Contain(IgnoresCancelled);
    }

    [Fact]
    public async Task Keeps_the_other_filters()
    {
        var sql = await CaptureSqlAsync(userId: 10, year: 2026, month: 12, organizationId: 1);

        sql.Should().Contain("\"UserId\" = @")
            .And.Contain("\"OrganizationId\" = @")
            .And.Contain("\"Date\" >= @")
            .And.Contain("\"Date\" < @");
    }

    private static async Task<string> CaptureSqlAsync(int? userId, int? year, int? month, int? organizationId)
    {
        var capture = new SqlCapture();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=invalid")
            .AddInterceptors(new OfflineConnection(), capture)
            .Options;
        await using var dbContext = new ApplicationDbContext(options);

        await new ReceiptRepository(dbContext).GetMonthlySummaryAsync(userId, year, month, organizationId);

        return capture.Sql.Should().ContainSingle().Subject;
    }

    private sealed class OfflineConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class SqlCapture : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Sql.Add(command.CommandText);
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(new DataTable().CreateDataReader()));
        }
    }
}
