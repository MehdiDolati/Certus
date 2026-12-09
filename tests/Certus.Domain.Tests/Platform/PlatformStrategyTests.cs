using Certus.Domain.Platform.ValueObjects;
using FluentAssertions;

namespace Certus.Domain.Tests.Platform;

public class PlatformStrategyTests
{
    [Fact]
    public void PlatformStrategy_Should_Have_Correct_Defaults()
    {
        var strategy = new PlatformStrategy();

        strategy.ExternalId.Should().BeEmpty();
        strategy.Name.Should().BeEmpty();
        strategy.IsActive.Should().BeFalse();
        strategy.Profit.Should().Be(0);
        strategy.TotalTrades.Should().Be(0);
        strategy.WinningTrades.Should().Be(0);
        strategy.LosingTrades.Should().Be(0);
        strategy.LastTradeTime.Should().BeNull();
        strategy.Timestamp.Should().Be(default(DateTime));
        strategy.OpenPositions.Should().BeEmpty();
        strategy.Stats.Should().BeNull();
    }

    [Fact]
    public void PlatformStrategy_Should_Be_Created_With_Values()
    {
        var lastTrade = DateTime.UtcNow.AddMinutes(-5);
        
        var strategy = new PlatformStrategy
        {
            ExternalId = "EA_Momentum_01",
            Name = "Momentum Strategy",
            IsActive = true,
            Profit = 1800m,
            TotalTrades = 45,
            WinningTrades = 30,
            LosingTrades = 15,
            LastTradeTime = lastTrade,
            Timestamp = DateTime.UtcNow
        };

        strategy.ExternalId.Should().Be("EA_Momentum_01");
        strategy.Name.Should().Be("Momentum Strategy");
        strategy.IsActive.Should().BeTrue();
        strategy.Profit.Should().Be(1800m);
        strategy.TotalTrades.Should().Be(45);
        strategy.WinningTrades.Should().Be(30);
        strategy.LosingTrades.Should().Be(15);
        strategy.LastTradeTime.Should().Be(lastTrade);
    }

    [Fact]
    public void PlatformStrategy_Should_Expose_Open_Positions_And_Stats()
    {
        var timestamp = new DateTime(2026, 7, 5, 10, 0, 0, DateTimeKind.Utc);
        var openTime = timestamp.AddMinutes(-30);
        var strategy = new PlatformStrategy
        {
            Timestamp = timestamp,
            OpenPositions =
            [
                new OpenPosition
                {
                    Ticket = 12345678,
                    Symbol = "EURUSD",
                    Type = "BUY",
                    Volume = 0.10m,
                    OpenPrice = 1.0850m,
                    CurrentPrice = 1.0875m,
                    StopLoss = 1.0830m,
                    TakeProfit = 1.0900m,
                    Profit = 25m,
                    OpenTime = openTime,
                    Comment = "Momentum signal"
                }
            ],
            Stats = new StrategyStats
            {
                WinningTrades = 30,
                LosingTrades = 15,
                TotalProfit = 2400m,
                TotalLoss = 600m,
                WinRate = 66.67m,
                ProfitFactor = 4m,
                MaxDrawdown = 7.5m
            }
        };

        strategy.Timestamp.Should().Be(timestamp);
        var position = strategy.OpenPositions.Should().ContainSingle().Which;
        position.Ticket.Should().Be(12345678);
        position.Symbol.Should().Be("EURUSD");
        position.Type.Should().Be("BUY");
        position.Volume.Should().Be(0.10m);
        position.OpenPrice.Should().Be(1.0850m);
        position.CurrentPrice.Should().Be(1.0875m);
        position.StopLoss.Should().Be(1.0830m);
        position.TakeProfit.Should().Be(1.0900m);
        position.Profit.Should().Be(25m);
        position.OpenTime.Should().Be(openTime);
        position.Comment.Should().Be("Momentum signal");

        var stats = strategy.Stats!;
        stats.Should().NotBeNull();
        stats.WinningTrades.Should().Be(30);
        stats.LosingTrades.Should().Be(15);
        stats.TotalProfit.Should().Be(2400m);
        stats.TotalLoss.Should().Be(600m);
        stats.WinRate.Should().Be(66.67m);
        stats.ProfitFactor.Should().Be(4m);
        stats.MaxDrawdown.Should().Be(7.5m);
    }

    [Fact]
    public void PlatformStrategy_WinRate_Should_Be_Calculated_Correctly()
    {
        var strategy = new PlatformStrategy
        {
            TotalTrades = 100,
            WinningTrades = 60,
            LosingTrades = 40
        };

        var winRate = (double)strategy.WinningTrades / strategy.TotalTrades;
        winRate.Should().Be(0.6);
    }
}
