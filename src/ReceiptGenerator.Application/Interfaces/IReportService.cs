using ReceiptGenerator.Application.DTOs;

namespace ReceiptGenerator.Application.Interfaces;

public interface IReportService
{
    Task<ReportSummaryResponse> GetMonthlySummaryAsync(
        int? userId, int? year, int? month, int? organizationId,
        CancellationToken cancellationToken = default);
}
