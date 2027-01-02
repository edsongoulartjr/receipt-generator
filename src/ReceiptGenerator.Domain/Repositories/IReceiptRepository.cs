using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Domain.Repositories;

public interface IReceiptRepository
{
    Task<(IReadOnlyList<Receipt> Items, int TotalCount)> GetByUserIdAsync(int userId, int page, int pageSize, int? month = null, int? year = null, bool includeCancelled = false, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Receipt> Items, int TotalCount)> GetAllPagedAsync(int page, int pageSize, int? month = null, int? year = null, bool includeCancelled = false, int? driverUserId = null, int? organizationId = null, CancellationToken cancellationToken = default);
    Task<Receipt?> GetByIdAndUserIdAsync(int id, int userId, CancellationToken cancellationToken = default);
    Task<Receipt?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    /// <param name="organizationId">Restringe aos motoristas da organização; nulo = sem filtro.</param>
    Task<IReadOnlyList<MonthlyReport>> GetMonthlySummaryAsync(int? userId, int? year, int? month, int? organizationId, CancellationToken cancellationToken = default);
    /// <summary>Numera e grava o recibo. Se for um reenvio (mesmo RequestId), não grava e devolve o id do já emitido.</summary>
    Task<int> AddAsync(Receipt receipt, CancellationToken cancellationToken = default);
    Task UpdateAsync(Receipt receipt, CancellationToken cancellationToken = default);
    Task CancelAsync(Receipt receipt, string? reason, CancellationToken cancellationToken = default);
}
