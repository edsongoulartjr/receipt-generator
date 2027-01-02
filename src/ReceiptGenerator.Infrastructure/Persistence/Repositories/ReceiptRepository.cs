using Microsoft.EntityFrameworkCore;
using ReceiptGenerator.Domain.Entities;
using ReceiptGenerator.Domain.Repositories;
using ReceiptGenerator.Domain.Time;

namespace ReceiptGenerator.Infrastructure.Persistence.Repositories;

public sealed class ReceiptRepository : IReceiptRepository
{
    private readonly ApplicationDbContext _context;

    public ReceiptRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<Receipt> Items, int TotalCount)> GetByUserIdAsync(
        int userId, int page, int pageSize, int? month = null, int? year = null,
        bool includeCancelled = false, CancellationToken cancellationToken = default)
    {
        var query = BaseQuery()
            .AsNoTracking()
            .Where(x => x.UserId == userId);

        query = ApplyFilters(query, month, year, includeCancelled);
        query = query.OrderByDescending(x => x.Date);

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, total);
    }

    public async Task<(IReadOnlyList<Receipt> Items, int TotalCount)> GetAllPagedAsync(
        int page, int pageSize, int? month = null, int? year = null,
        bool includeCancelled = false, int? driverUserId = null, int? organizationId = null,
        CancellationToken cancellationToken = default)
    {
        var query = BaseQuery().AsNoTracking();

        if (driverUserId.HasValue) query = query.Where(x => x.UserId == driverUserId.Value);
        if (organizationId.HasValue) query = query.Where(x => x.User!.OrganizationId == organizationId.Value);
        query = ApplyFilters(query, month, year, includeCancelled);
        query = query.OrderByDescending(x => x.Date);

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, total);
    }

    private static IQueryable<Receipt> ApplyFilters(
        IQueryable<Receipt> query, int? month, int? year, bool includeCancelled)
    {
        if (!includeCancelled) query = query.Where(x => x.CancelledAt == null);
        return ApplyPeriod(query, year, month);
    }

    /// <summary>
    /// Filtra pelo mês/ano do calendário de Brasília (Date é gravado em UTC).
    /// Com ano, usa intervalo em UTC (aproveita o índice UserId+Date); só com mês, converte no SQL.
    /// </summary>
    private static IQueryable<Receipt> ApplyPeriod(IQueryable<Receipt> query, int? year, int? month)
    {
        if (year.HasValue)
        {
            var (start, end) = month.HasValue
                ? BrazilTime.MonthRangeUtc(year.Value, month.Value)
                : BrazilTime.YearRangeUtc(year.Value);
            return query.Where(x => x.Date >= start && x.Date < end);
        }

        if (month.HasValue)
        {
            return query.Where(x =>
                TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.Date, BrazilTime.TimeZoneId).Month == month.Value);
        }

        return query;
    }

    public Task<Receipt?> GetByIdAndUserIdAsync(int id, int userId, CancellationToken cancellationToken = default)
    {
        return BaseQuery().FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
    }

    public Task<Receipt?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return BaseQuery().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<MonthlyReport>> GetMonthlySummaryAsync(
        int? userId, int? year, int? month, int? organizationId, CancellationToken cancellationToken = default)
    {
        // Recibo cancelado não é faturamento.
        var query = _context.Receipts.Where(x => x.CancelledAt == null);
        if (userId.HasValue) query = query.Where(x => x.UserId == userId.Value);
        if (organizationId.HasValue) query = query.Where(x => x.User!.OrganizationId == organizationId.Value);
        query = ApplyPeriod(query, year, month);
        return await QueryMonthlySummary(query, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<MonthlyReport>> QueryMonthlySummary(
        IQueryable<Receipt> source, CancellationToken cancellationToken)
    {
        // EF Core não traduz construtores posicionais de record diretamente no Select após GroupBy.
        // Projeta para tipo anônimo no SQL (suportado) e materializa em memória.
        // Agrupa pelo mês de Brasília: AT TIME ZONE 'America/Sao_Paulo' no SQL
        var rows = await source
            .Select(x => new
            {
                Local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.Date, BrazilTime.TimeZoneId),
                x.Amount
            })
            .GroupBy(x => new { x.Local.Year, x.Local.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Count = g.Count(),
                TotalAmount = g.Sum(x => x.Amount)
            })
            .OrderByDescending(x => x.Year)
            .ThenByDescending(x => x.Month)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(x => new MonthlyReport(x.Year, x.Month, x.Count, x.TotalAmount)).ToList();
    }

    public Task<int> AddAsync(Receipt receipt, CancellationToken cancellationToken = default)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(token => AddInTransactionAsync(receipt, token), cancellationToken);
    }

    private async Task<int> AddInTransactionAsync(Receipt receipt, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // Trava o motorista até o commit: emissões simultâneas dele entram em fila.
        // Sem isso, duas leem o mesmo último número, ou não enxergam o reenvio uma da outra.
        await _context.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Users" WHERE "Id" = {receipt.UserId} FOR NO KEY UPDATE""",
            cancellationToken).ConfigureAwait(false);

        var fromDriver = _context.Receipts.Where(x => x.UserId == receipt.UserId);

        if (receipt.RequestId is { } requestId)
        {
            var issuedId = await fromDriver
                .Where(x => x.RequestId == requestId)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (issuedId.HasValue) return issuedId.Value;
        }

        var lastNumber = await fromDriver.MaxAsync(x => (int?)x.Number, cancellationToken).ConfigureAwait(false);
        receipt.SetNumber((lastNumber ?? 0) + 1);
        _context.Receipts.Add(receipt);

        // Só confirma no contexto depois do commit, para a nova tentativa poder inserir de novo
        await _context.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        _context.ChangeTracker.AcceptAllChanges();

        return receipt.Id;
    }

    public async Task UpdateAsync(Receipt receipt, CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CancelAsync(Receipt receipt, string? reason, CancellationToken cancellationToken = default)
    {
        receipt.Cancel(reason);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private IQueryable<Receipt> BaseQuery()
    {
        return _context.Receipts
            .Include(x => x.Client)
            .Include(x => x.User)
                .ThenInclude(u => u!.Organization);
    }
}
