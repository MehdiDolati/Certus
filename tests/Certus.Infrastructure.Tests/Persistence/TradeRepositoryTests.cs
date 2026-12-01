using Certus.Domain.Execution.Aggregates;
using Certus.Domain.Execution.Entities;
using Certus.Domain.Execution.Enums;
using Certus.Domain.Execution.Repositories;
using Certus.Domain.SharedKernel;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

public class TradeRepositoryTests : IDisposable
{
    private readonly CertusDbContext _db;
    private readonly ITradeRepository _repository;

    public TradeRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new CertusDbContext(options);
        _repository = new TradeRepository(_db);
    }

    [Fact]
    public async Task TradeRepository_AddAndGet_Should_FilterSortCountAndUpdateTrades()
    {
        var portfolioId = Guid.NewGuid();
        var strategyId = Guid.NewGuid();
        var older = CreateTrade(portfolioId, strategyId, "BTC/USD", "Breakout signal", isOpen: true);
        await Task.Delay(20);
        var newer = CreateTrade(portfolioId, strategyId, "BTC/USD", "Breakout continuation", isOpen: true);
        var unrelated = CreateTrade(Guid.NewGuid(), Guid.NewGuid(), "ETH/USD", "Mean reversion", isOpen: false);

        await _repository.AddAsync(older);
        await _repository.AddAsync(newer);
        await _repository.AddAsync(unrelated);
        (await _repository.SaveChangesAsync()).Should().BeGreaterThan(0);

        (await _repository.GetByIdAsync(older.Id)).Should().NotBeNull();
        (await _repository.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
        (await _repository.GetByPortfolioIdAsync(portfolioId))
            .Select(trade => trade.Id).Should().BeEquivalentTo([older.Id, newer.Id]);
        (await _repository.GetByStrategyIdAsync(strategyId))
            .Select(trade => trade.Id).Should().BeEquivalentTo([older.Id, newer.Id]);
        (await _repository.GetOpenTradesAsync(null, null))
            .Select(trade => trade.Id).Should().BeEquivalentTo([older.Id, newer.Id]);
        (await _repository.GetOpenTradesAsync(portfolioId, strategyId))
            .Select(trade => trade.Id).Should().BeEquivalentTo([older.Id, newer.Id]);

        var from = older.EntryTime.AddSeconds(-1);
        var to = newer.EntryTime.AddSeconds(1);
        var filtered = await _repository.GetFilteredAsync(
            portfolioId,
            strategyId,
            new Symbol("BTC/USD", AssetClass.Crypto),
            TradeSide.Long,
            TradeStatus.Open,
            from,
            to,
            "Breakout",
            page: 1,
            pageSize: 1);
        var secondPage = await _repository.GetFilteredAsync(
            portfolioId,
            strategyId,
            new Symbol("BTC/USD", AssetClass.Crypto),
            TradeSide.Long,
            TradeStatus.Open,
            from,
            to,
            "Breakout",
            page: 2,
            pageSize: 1);

        filtered.Should().ContainSingle().Which.Id.Should().Be(newer.Id);
        secondPage.Should().ContainSingle().Which.Id.Should().Be(older.Id);
        (await _repository.CountFilteredAsync(
            portfolioId,
            strategyId,
            new Symbol("BTC/USD", AssetClass.Crypto),
            TradeSide.Long,
            TradeStatus.Open,
            from,
            to,
            "Breakout")).Should().Be(2);
        (await _repository.GetFilteredAsync(
            null, null, null, null, null, null, null, null, page: 1, pageSize: 10))
            .Should().HaveCount(3);
        (await _repository.CountFilteredAsync(
            null, null, null, null, null, null, null, null)).Should().Be(3);

        newer.Cancel("Cancel the test trade");
        _repository.Update(newer);
        await _repository.SaveChangesAsync();

        (await _repository.GetByIdAsync(newer.Id))!.Status.Should().Be(TradeStatus.Cancelled);
    }

    private static Trade CreateTrade(
        Guid portfolioId,
        Guid strategyId,
        string symbol,
        string reason,
        bool isOpen)
    {
        var trade = new Trade(
            Guid.NewGuid(),
            strategyId,
            portfolioId,
            new Symbol(symbol, AssetClass.Crypto),
            TradeSide.Long,
            100m,
            1m,
            reason);
        if (isOpen)
        {
            var order = new Order(
                Guid.NewGuid(),
                trade.Id,
                symbol,
                TradeSide.Long,
                OrderType.Market,
                1m,
                ExecutionVenue.Simulated);
            order.Fill(1m, 100m, 0m);
            trade.Open(order);
        }

        return trade;
    }

    public void Dispose() => _db.Dispose();
}
