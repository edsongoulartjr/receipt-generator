using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Services;

namespace ReceiptGenerator.Application.Interfaces;

public interface IReceiptService
{
    Task<PagedResponse<ReceiptResponse>> GetByUserIdAsync(int userId, int page, int pageSize, int? month = null, int? year = null, bool includeCancelled = false, CancellationToken cancellationToken = default);
    Task<PagedResponse<ReceiptResponse>> GetAllAsync(AdminScope scope, int page, int pageSize, int? month = null, int? year = null, bool includeCancelled = false, int? driverUserId = null, CancellationToken cancellationToken = default);
Task<ReceiptResponse?> GetByIdAsync(int id, int userId, CancellationToken cancellationToken = default);
    Task<ReceiptResponse?> GetByAnyIdAsync(int id, AdminScope scope, CancellationToken cancellationToken = default);
    /// <param name="adminScope">Escopo do admin que emite em nome de um motorista; nulo para motorista.</param>
    Task<ReceiptResponse?> CreateAsync(int requestingUserId, AdminScope? adminScope, ReceiptRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(int id, int userId, ReceiptRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateByAnyIdAsync(int id, AdminScope scope, ReceiptRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, int userId, string? reason = null, CancellationToken cancellationToken = default);
    Task<bool> DeleteByAnyIdAsync(int id, AdminScope scope, string? reason = null, CancellationToken cancellationToken = default);
    Task<byte[]?> GeneratePdfAsync(int id, int userId, CancellationToken cancellationToken = default);
    Task<byte[]?> GeneratePdfByAnyIdAsync(int id, AdminScope scope, CancellationToken cancellationToken = default);
}
