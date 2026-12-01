using System.Text.Json;
using Certus.Domain.Platform.ValueObjects;
using Certus.Infrastructure.Platform.Plugins.MetaTrader4;
using FluentAssertions;

namespace Certus.Infrastructure.Tests;

public class Mt4JsonSerializerTests
{
    private readonly Mt4JsonSerializer _sut = new();

    [Fact]
    public void SerializePortfolio_Should_EmitMt4PortfolioShape()
    {
        var timestamp = DateTime.UtcNow;
        var portfolio = new PlatformPortfolio
        {
            ExternalId = "portfolio-1",
            Name = "Primary",
            Balance = 10_000m,
            Equity = 10_250m,
            Margin = 100m,
            FreeMargin = 10_150m,
            Profit = 250m,
            Timestamp = timestamp,
            Strategies =
            [
                new PlatformStrategy
                {
                    ExternalId = "strategy-1",
                    Name = "Momentum",
                    IsActive = true,
                    Profit = 125m,
                    TotalTrades = 10,
                    WinningTrades = 7,
                    LosingTrades = 3,
                    LastTradeTime = timestamp.AddMinutes(-1)
                }
            ]
        };

        using var document = JsonDocument.Parse(_sut.SerializePortfolio(portfolio));
        var root = document.RootElement;

        root.GetProperty("timestamp").GetDateTime().Should().Be(timestamp);
        root.GetProperty("portfolio").GetProperty("id").GetString().Should().Be("portfolio-1");
        root.GetProperty("portfolio").GetProperty("free_margin").GetDecimal().Should().Be(10_150m);
        root.GetProperty("strategies").GetArrayLength().Should().Be(1);
        root.GetProperty("strategies")[0].GetProperty("winning_trades").GetInt32().Should().Be(7);
    }

    [Fact]
    public void SerializeStrategy_Should_UseCamelCaseAndPreserveNestedData()
    {
        var strategy = new PlatformStrategy
        {
            ExternalId = "strategy-1",
            Name = "Momentum",
            IsActive = true,
            OpenPositions = [new OpenPosition { Ticket = 42, Symbol = "EURUSD" }]
        };

        using var document = JsonDocument.Parse(_sut.SerializeStrategy(strategy));

        document.RootElement.GetProperty("externalId").GetString().Should().Be("strategy-1");
        document.RootElement.GetProperty("isActive").GetBoolean().Should().BeTrue();
        document.RootElement.GetProperty("openPositions")[0].GetProperty("ticket").GetInt32().Should().Be(42);
    }

    [Fact]
    public void SerializeTrade_Should_UseCamelCaseContract()
    {
        var trade = CreateTrade();

        using var document = JsonDocument.Parse(_sut.SerializeTrade(trade));

        document.RootElement.GetProperty("externalId").GetString().Should().Be("trade-1");
        document.RootElement.GetProperty("strategyExternalId").GetString().Should().Be("strategy-1");
        document.RootElement.GetProperty("openPrice").GetDecimal().Should().Be(1.08m);
    }

    [Fact]
    public void SerializeTrades_Should_EmitTimestampAndSnakeCaseTradeFields()
    {
        using var document = JsonDocument.Parse(_sut.SerializeTrades([CreateTrade()]));
        var root = document.RootElement;

        root.GetProperty("timestamp").GetDateTime().Kind.Should().Be(DateTimeKind.Utc);
        root.GetProperty("trades").GetArrayLength().Should().Be(1);
        root.GetProperty("trades")[0].GetProperty("strategy_id").GetString().Should().Be("strategy-1");
        root.GetProperty("trades")[0].GetProperty("side").GetString().Should().Be("buy");
        root.GetProperty("trades")[0].GetProperty("open_price").GetDecimal().Should().Be(1.08m);
    }

    private static PlatformTrade CreateTrade() =>
        new()
        {
            ExternalId = "trade-1",
            StrategyExternalId = "strategy-1",
            Symbol = "EURUSD",
            Side = TradeSide.Buy,
            Volume = 0.1m,
            OpenPrice = 1.08m,
            OpenTime = DateTime.UtcNow
        };
}
