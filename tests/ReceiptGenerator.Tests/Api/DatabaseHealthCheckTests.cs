#pragma warning disable EF1001 // O fake herda do histórico interno do Npgsql para não precisar de um banco real

using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations.Internal;
using ReceiptGenerator.Api.Health;
using ReceiptGenerator.Infrastructure.Persistence;

namespace ReceiptGenerator.Tests.Api;

public sealed class DatabaseHealthCheckTests
{
    // O EF cria os fakes por tipo; os testes desta classe rodam em sequência.
    private static bool _canConnect;
    private static Func<IEnumerable<string>> _applied = () => [];

    [Fact]
    public async Task Healthy_when_all_migrations_are_applied()
    {
        var result = await CheckAsync(canConnect: true, all => all);

        result.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Unhealthy_when_a_migration_is_pending()
    {
        var result = await CheckAsync(canConnect: true, all => all.SkipLast(1));

        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().MatchRegex(@"Pending migrations: \d{14}_\w+");
    }

    [Fact]
    public async Task Healthy_when_database_has_migrations_unknown_to_the_code()
    {
        var result = await CheckAsync(canConnect: true, all => all.Append("20260829044950_AddSubscription"));

        result.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Unhealthy_when_database_is_unreachable()
    {
        var result = await CheckAsync(canConnect: false, all => all);

        result.Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Unhealthy_when_migration_history_cannot_be_read()
    {
        var result = await CheckAsync(canConnect: true, _ => throw new InvalidOperationException("sem acesso"));

        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    private static async Task<HealthCheckResult> CheckAsync(
        bool canConnect, Func<IEnumerable<string>, IEnumerable<string>> applied)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=invalid")
            .ReplaceService<IRelationalDatabaseCreator, FakeDatabaseCreator>()
            .ReplaceService<IHistoryRepository, FakeHistoryRepository>()
            .Options;
        await using var dbContext = new ApplicationDbContext(options);

        var all = dbContext.Database.GetMigrations().ToList();
        _canConnect = canConnect;
        _applied = () => applied(all);

        return await new DatabaseHealthCheck(dbContext).CheckHealthAsync(new HealthCheckContext());
    }

    private sealed class FakeDatabaseCreator(RelationalDatabaseCreatorDependencies dependencies)
        : RelationalDatabaseCreator(dependencies)
    {
        public override Task<bool> CanConnectAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_canConnect);

        public override bool Exists() => _canConnect;
        public override bool HasTables() => true;
        public override void Create() => throw new NotSupportedException();
        public override void Delete() => throw new NotSupportedException();
    }

    private sealed class FakeHistoryRepository(HistoryRepositoryDependencies dependencies)
        : NpgsqlHistoryRepository(dependencies)
    {
        public override Task<IReadOnlyList<HistoryRow>> GetAppliedMigrationsAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<HistoryRow>>(
                _applied().Select(id => new HistoryRow(id, "10.0.0")).ToList());
    }
}
