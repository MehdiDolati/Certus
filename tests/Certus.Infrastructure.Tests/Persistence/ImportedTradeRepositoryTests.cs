using Certus.Domain.Platform.Repositories;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories.Platform;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

public class ImportedTradeRepositoryTests : IDisposable
{
    private readonly CertusDbContext _db;
    private readonly IImportedTradeRepository _repository;

    public ImportedTradeRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new CertusDbContext(options);
        _repository = new ImportedTradeRepository(_db);
    }

    [Fact]
    public async Task ImportedTradeRepository_Queries_Should_FilterOrderCountAndUpdateTrades()
    {
        var strategyId = Guid.NewGuid();
        var portfolioId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var olderClosed = CreateTrade(
            "trade-1", strategyId, portfolioId, now.AddDays(-2), now.AddDays(-1), 100m, -2m, -1m);
        var newerClosed = CreateTrade(
            "trade-2", strategyId, portfolioId, now.AddDays(-1), now, -50m, -1m, 0m);
        var openTrade = CreateTrade(
            "trade-3", strategyId, portfolioId, now.AddHours(-2), null, 5m, 0m, 0m);
        var unrelated = CreateTrade(
            "trade-4", Guid.NewGuid(), Guid.NewGuid(), now, now, 10m, 0m, 0m);

        await _repository.AddAsync(olderClosed);
        await _repository.AddAsync(newerClosed);
        await _repository.AddAsync(openTrade);
        await _repository.AddAsync(unrelated);
        await _db.SaveChangesAsync();

        (await _repository.GetByExternalIdAsync("trade-1")).Should().NotBeNull();
        (await _repository.GetByExternalIdAsync("missing")).Should().BeNull();
        (await _repository.GetByStrategyIdAsync(strategyId))
            .Select(trade => trade.ExternalId).Should().ContainInOrder("trade-3", "trade-2", "trade-1");
        (await _repository.GetByPortfolioIdAsync(portfolioId))
            .Select(trade => trade.ExternalId).Should().ContainInOrder("trade-3", "trade-2", "trade-1");
        (await _repository.GetByDateRangeAsync(now.AddDays(-2), now.AddDays(-1)))
            .Select(trade => trade.ExternalId).Should().ContainInOrder("trade-2", "trade-1");
        (await _repository.GetOpenTradesAsync())
            .Select(trade => trade.ExternalId).Should().ContainSingle().Which.Should().Be("trade-3");
        (await _repository.GetOpenTradesAsync(strategyId))
            .Select(trade => trade.ExternalId).Should().ContainSingle().Which.Should().Be("trade-3");
        (await _repository.GetOpenTradesAsync(Guid.NewGuid())).Should().BeEmpty();
        (await _repository.GetCountByStrategyAsync(strategyId)).Should().Be(3);
        (await _repository.GetTotalPnLByStrategyAsync(strategyId)).Should().Be(46m);

        openTrade.Profit = 25m;
        _repository.Update(openTrade);
        await _db.SaveChangesAsync();

        (await _repository.GetByExternalIdAsync("trade-3"))!.Profit.Should().Be(25m);
    }

    private static ImportedTrade CreateTrade(
        string externalId,
        Guid strategyId,
        Guid portfolioId,
        DateTime openTime,
        DateTime? closeTime,
        decimal profit,
        decimal commission,
        decimal swap) =>
        new()
        {
            Id = Guid.NewGuid(),
            ExternalId = externalId,
            StrategyId = strategyId,
            PortfolioId = portfolioId,
            ConnectionId = Guid.NewGuid(),
            Symbol = "EURUSD",
            Side = "Buy",
            Volume = 0.1m,
            OpenPrice = 1.08m,
            ClosePrice = closeTime.HasValue ? 1.09m : null,
            Profit = profit,
            Commission = commission,
            Swap = swap,
            OpenTime = openTime,
            CloseTime = closeTime,
            ImportedAt = DateTime.UtcNow
        };

    public void Dispose() => _db.Dispose();
}
