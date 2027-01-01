using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ReceiptGenerator.Infrastructure.Persistence;

namespace ReceiptGenerator.Api.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly ApplicationDbContext _dbContext;

    public DatabaseHealthCheck(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _dbContext.Database.CanConnectAsync(cancellationToken))
                return HealthCheckResult.Unhealthy("Database connection failed.");

            // Sem uma migration que o código espera, o login falha mesmo com o banco no ar.
            // Migrations que só existem no banco não contam como pendentes.
            var pending = (await _dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();

            return pending.Count == 0
                ? HealthCheckResult.Healthy("Database is reachable and up to date.")
                : HealthCheckResult.Unhealthy($"Pending migrations: {string.Join(", ", pending)}.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("Database check failed.", exception);
        }
    }
}
