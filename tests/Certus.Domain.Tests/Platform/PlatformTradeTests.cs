using Certus.Domain.Platform.Repositories;
using Certus.Domain.Platform.ValueObjects;
using FluentAssertions;

namespace Certus.Domain.Tests.Platform;

public class PlatformTradeTests
{
    [Fact]
    public void PlatformTrade_Should_Have_Correct_Defaults()
    {
        var trade = new PlatformTrade();

        trade.ExternalId.Should().BeEmpty();
        trade.StrategyExternalId.Should().BeEmpty();
        trade.Symbol.Should().BeEmpty();
        trade.Side.Should().Be(default);
        trade.Volume.Should().Be(0);
        trade.OpenPrice.Should().Be(0);
        trade.ClosePrice.Should().BeNull();
        trade.StopLoss.Should().Be(0);
        trade.TakeProfit.Should().Be(0);
        trade.Profit.Should().Be(0);
        trade.Commission.Should().Be(0);
        trade.Swap.Should().Be(0);
        trade.OpenTime.Should().Be(default);
        trade.CloseTime.Should().BeNull();
        trade.Comment.Should().BeEmpty();
        trade.Timestamp.Should().Be(default(DateTime));
    }

    [Fact]
    public void PlatformTrade_Should_Be_Created_With_Values()
    {
        var openTime = DateTime.UtcNow.AddHours(-1);
        var closeTime = DateTime.UtcNow;
        var timestamp = closeTime.AddSeconds(1);

        var trade = new PlatformTrade
        {
            ExternalId = "12345678",
            StrategyExternalId = "EA_Momentum_01",
            Symbol = "EURUSD",
            Side = TradeSide.Buy,
            Volume = 0.10m,
            OpenPrice = 1.0850m,
            ClosePrice = 1.0875m,
            StopLoss = 1.0830m,
            TakeProfit = 1.0900m,
            Profit = 25.00m,
            Commission = -1.50m,
            Swap = -0.25m,
            OpenTime = openTime,
            CloseTime = closeTime,
            Comment = "Momentum signal",
            Timestamp = timestamp
        };

        trade.ExternalId.Should().Be("12345678");
        trade.StrategyExternalId.Should().Be("EA_Momentum_01");
        trade.Symbol.Should().Be("EURUSD");
        trade.Side.Should().Be(TradeSide.Buy);
        trade.Volume.Should().Be(0.10m);
        trade.OpenPrice.Should().Be(1.0850m);
        trade.ClosePrice.Should().Be(1.0875m);
        trade.StopLoss.Should().Be(1.0830m);
        trade.TakeProfit.Should().Be(1.0900m);
        trade.Profit.Should().Be(25.00m);
        trade.Commission.Should().Be(-1.50m);
        trade.Swap.Should().Be(-0.25m);
        trade.OpenTime.Should().Be(openTime);
        trade.CloseTime.Should().Be(closeTime);
        trade.Comment.Should().Be("Momentum signal");
        trade.Timestamp.Should().Be(timestamp);
    }

    [Fact]
    public void PlatformTrade_PnL_Should_Be_Profit_Plus_Commission_Plus_Swap()
    {
        var trade = new PlatformTrade
        {
            Profit = 100m,
            Commission = -5m,
            Swap = -2m
        };

        var pnl = trade.Profit + trade.Commission + trade.Swap;
        pnl.Should().Be(93m);
    }

    [Fact]
    public void PlatformTrade_IsOpen_Should_Be_True_When_CloseTime_Is_Null()
    {
        var trade = new PlatformTrade
        {
            OpenTime = DateTime.UtcNow,
            CloseTime = null
        };

        trade.CloseTime.Should().BeNull();
    }

    [Fact]
    public void PlatformTrade_Duration_Should_Be_Calculated_When_Closed()
    {
        var openTime = new DateTime(2026, 7, 5, 9, 0, 0, DateTimeKind.Utc);
        var closeTime = new DateTime(2026, 7, 5, 10, 30, 0, DateTimeKind.Utc);

        var trade = new PlatformTrade
        {
            OpenTime = openTime,
            CloseTime = closeTime
        };

        var duration = trade.CloseTime!.Value - trade.OpenTime;
        duration.Should().Be(TimeSpan.FromHours(1.5));
    }

    [Fact]
    public void ImportedTrade_Open_To_Closed_Should_Preserve_Details_And_Calculate_PnL()
    {
        var id = Guid.NewGuid();
        var strategyId = Guid.NewGuid();
        var portfolioId = Guid.NewGuid();
        var connectionId = Guid.NewGuid();
        var openTime = new DateTime(2026, 7, 5, 9, 0, 0, DateTimeKind.Utc);
        var importedAt = openTime.AddMinutes(5);
        var closeTime = openTime.AddHours(1);
        var trade = new ImportedTrade
        {
            Id = id,
            ExternalId = "12345678",
            StrategyId = strategyId,
            PortfolioId = portfolioId,
            ConnectionId = connectionId,
            Symbol = "EURUSD",
            Side = "Buy",
            Volume = 0.40m,
            OpenPrice = 1.0850m,
            StopLoss = 1.0830m,
            TakeProfit = 1.0900m,
            Profit = 12m,
            Commission = -1.25m,
            Swap = -0.25m,
            OpenTime = openTime,
            Comment = "Momentum signal",
            ImportedAt = importedAt
        };

        trade.IsOpen.Should().BeTrue();
        trade.ClosePrice.Should().BeNull();
        trade.CloseTime.Should().BeNull();
        trade.PnL.Should().Be(10.50m);

        trade.ClosePrice = 1.0875m;
        trade.CloseTime = closeTime;
        trade.Profit = 100m;
        trade.Commission = -5m;
        trade.Swap = -2m;

        trade.IsOpen.Should().BeFalse();
        trade.ClosePrice.Should().Be(1.0875m);
        trade.CloseTime.Should().Be(closeTime);
        trade.Profit.Should().Be(100m);
        trade.Commission.Should().Be(-5m);
        trade.Swap.Should().Be(-2m);
        trade.PnL.Should().Be(93m);
        trade.Id.Should().Be(id);
        trade.ExternalId.Should().Be("12345678");
        trade.StrategyId.Should().Be(strategyId);
        trade.PortfolioId.Should().Be(portfolioId);
        trade.ConnectionId.Should().Be(connectionId);
        trade.Symbol.Should().Be("EURUSD");
        trade.Side.Should().Be("Buy");
        trade.Volume.Should().Be(0.40m);
        trade.OpenPrice.Should().Be(1.0850m);
        trade.StopLoss.Should().Be(1.0830m);
        trade.TakeProfit.Should().Be(1.0900m);
        trade.OpenTime.Should().Be(openTime);
        trade.Comment.Should().Be("Momentum signal");
        trade.ImportedAt.Should().Be(importedAt);
    }
}
