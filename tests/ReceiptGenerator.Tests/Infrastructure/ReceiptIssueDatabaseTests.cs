using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using ReceiptGenerator.Domain.Entities;
using ReceiptGenerator.Infrastructure.Persistence;
using ReceiptGenerator.Infrastructure.Persistence.Repositories;

namespace ReceiptGenerator.Tests.Infrastructure;

/// <summary>
/// Emissão simultânea só se prova com um PostgreSQL real. Roda quando TEST_POSTGRES tem a conexão de um
/// banco descartável (o CI cria um); sem ela, os testes aparecem como ignorados.
/// </summary>
public sealed class ReceiptIssueDatabaseTests : IClassFixture<ReceiptIssueDatabaseTests.Database>
{
    private const int Simultaneous = 12;

    [PostgresFact]
    public async Task Resending_the_same_request_returns_the_first_receipt()
    {
        var driver = await CreateDriverAsync();
        var requestId = Guid.NewGuid();

        var first = await IssueAsync(driver, requestId);
        var second = await IssueAsync(driver, requestId);

        second.Should().Be(first);
        (await NumbersAsync(driver)).Should().Equal(1);
    }

    [PostgresFact]
    public async Task Simultaneous_resends_issue_a_single_receipt()
    {
        var driver = await CreateDriverAsync();
        var requestId = Guid.NewGuid();

        var ids = await Task.WhenAll(Enumerable.Range(0, Simultaneous).Select(_ => IssueAsync(driver, requestId)));

        ids.Distinct().Should().ContainSingle();
        (await NumbersAsync(driver)).Should().Equal(1);
    }

    [PostgresFact]
    public async Task Simultaneous_receipts_get_sequential_numbers()
    {
        var driver = await CreateDriverAsync();

        await Task.WhenAll(Enumerable.Range(0, Simultaneous).Select(_ => IssueAsync(driver, Guid.NewGuid())));

        (await NumbersAsync(driver)).Should().Equal(Enumerable.Range(1, Simultaneous));
    }

    [PostgresFact]
    public async Task Requests_without_id_still_issue_one_receipt_each()
    {
        var driver = await CreateDriverAsync();

        await IssueAsync(driver, requestId: null);
        await IssueAsync(driver, requestId: null);

        (await NumbersAsync(driver)).Should().Equal(1, 2);
    }

    [PostgresFact]
    public async Task Request_id_and_numbering_are_separate_for_each_driver()
    {
        var requestId = Guid.NewGuid();
        var (one, other) = (await CreateDriverAsync(), await CreateDriverAsync());

        await IssueAsync(one, requestId);
        await IssueAsync(other, requestId);

        (await NumbersAsync(one)).Should().Equal(1);
        (await NumbersAsync(other)).Should().Equal(1);
    }

    [PostgresFact]
    public async Task Database_rejects_a_repeated_request_id()
    {
        var driver = await CreateDriverAsync();
        var requestId = Guid.NewGuid();
        await IssueAsync(driver, requestId);

        await using var context = Database.CreateContext();
        context.Receipts.Add(NewReceipt(driver, requestId));

        await context.Invoking(x => x.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }

    private static Receipt NewReceipt(int driver, Guid? requestId) =>
        new(null, driver, "Corrida", 88m, requestId: requestId);

    private static async Task<int> IssueAsync(int driver, Guid? requestId)
    {
        await using var context = Database.CreateContext();
        return await new ReceiptRepository(context).AddAsync(NewReceipt(driver, requestId));
    }

    private static async Task<List<int>> NumbersAsync(int driver)
    {
        await using var context = Database.CreateContext();
        return await context.Receipts.Where(x => x.UserId == driver).Select(x => x.Number).Order().ToListAsync();
    }

    private static async Task<int> CreateDriverAsync()
    {
        await using var context = Database.CreateContext();
        var driver = new User($"teste-{Guid.NewGuid():N}", "hash", UserRole.Driver, "Motorista Teste");
        context.Users.Add(driver);
        await context.SaveChangesAsync();
        return driver.Id;
    }

    public sealed class Database : IAsyncLifetime
    {
        public static string? ConnectionString => Environment.GetEnvironmentVariable("TEST_POSTGRES");

        public static ApplicationDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(ConnectionString, npgsql =>
                    npgsql.ExecutionStrategy(dependencies => new SafeRetryExecutionStrategy(dependencies)))
                .Options);

        public async Task InitializeAsync()
        {
            if (string.IsNullOrEmpty(ConnectionString)) return;
            await using var context = CreateContext();
            await context.Database.MigrateAsync();
        }

        public Task DisposeAsync() => Task.CompletedTask;
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrEmpty(Database.ConnectionString)) Skip = "Defina TEST_POSTGRES para rodar.";
        }
    }
}
