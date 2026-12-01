using Certus.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

public class SeedDataTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private CertusDbContext _db = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new CertusDbContext(options);
        await _db.Database.EnsureCreatedAsync();
    }

    [Fact]
    public async Task SeedData_SeedAsync_Should_CreateSampleDataOnce()
    {
        await SeedData.SeedAsync(_db);

        (await _db.Portfolios.CountAsync()).Should().Be(5);
        (await _db.Strategies.CountAsync()).Should().Be(12);
        (await _db.Trades.CountAsync()).Should().Be(148);
        (await _db.PerformanceSnapshots.CountAsync()).Should().Be(450);

        await SeedData.SeedAsync(_db);

        (await _db.Portfolios.CountAsync()).Should().Be(5);
        (await _db.Strategies.CountAsync()).Should().Be(12);
        (await _db.Trades.CountAsync()).Should().Be(148);
        (await _db.PerformanceSnapshots.CountAsync()).Should().Be(450);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
