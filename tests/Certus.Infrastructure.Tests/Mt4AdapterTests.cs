using System.Text.Json;
using Certus.Domain.Platform.Enums;
using Certus.Domain.Platform.ValueObjects;
using Certus.Infrastructure.Platform.Plugins.MetaTrader4;
using FluentAssertions;

namespace Certus.Infrastructure.Tests;

public class Mt4AdapterTests : IDisposable
{
    private readonly string _testDir;

    public Mt4AdapterTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"certus_mt4_adapter_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, true);
    }

    [Fact]
    public async Task ConnectAsync_Should_Succeed_When_File_Path_Exists()
    {
        var portfolioPath = Path.Combine(_testDir, "portfolio_status.json");
        File.WriteAllText(portfolioPath, "{}");

        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = portfolioPath
        };
        var adapter = new Mt4Adapter(config);

        var result = await adapter.ConnectAsync(config);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ConnectAsync_Should_Succeed_When_Directory_Path_Contains_Portfolio_File()
    {
        var portfolioPath = Path.Combine(_testDir, "portfolio_status.json");
        File.WriteAllText(portfolioPath, "{}");

        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = _testDir  // directory path, not file path
        };
        var adapter = new Mt4Adapter(config);

        var result = await adapter.ConnectAsync(config);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ConnectAsync_Should_Fail_When_Path_Does_Not_Exist()
    {
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = @"C:\NonExistent_FakePath_12345\portfolio_status.json"
        };
        var adapter = new Mt4Adapter(config);

        var result = await adapter.ConnectAsync(config);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ConnectAsync_Should_Fail_When_Directory_Missing_Portfolio_File()
    {
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = _testDir  // directory exists but no portfolio_status.json
        };
        var adapter = new Mt4Adapter(config);

        var result = await adapter.ConnectAsync(config);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("portfolio_status.json");
    }

    [Fact]
    public async Task ConnectAsync_Should_Fail_When_File_Path_Not_Found()
    {
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = Path.Combine(_testDir, "nonexistent.json")
        };
        var adapter = new Mt4Adapter(config);

        var result = await adapter.ConnectAsync(config);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Path not found");
    }

    [Fact]
    public async Task ConnectAsync_Should_Not_Create_Directory()
    {
        var fakeDir = Path.Combine(_testDir, "should_not_exist");
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = Path.Combine(fakeDir, "portfolio_status.json")
        };
        var adapter = new Mt4Adapter(config);

        await adapter.ConnectAsync(config);

        Directory.Exists(fakeDir).Should().BeFalse();
    }

    [Fact]
    public async Task ConnectAsync_Should_Succeed_With_Empty_FilePath()
    {
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = null
        };
        var adapter = new Mt4Adapter(config);

        var result = await adapter.ConnectAsync(config);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task GetStatusAsync_Should_ReflectConnectAndDisconnect()
    {
        var (adapter, config) = CreateAdapter();

        (await adapter.GetStatusAsync()).IsConnected.Should().BeFalse();
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();
        (await adapter.GetStatusAsync()).IsConnected.Should().BeTrue();

        await adapter.DisconnectAsync();

        (await adapter.GetStatusAsync()).IsConnected.Should().BeFalse();
    }

    [Fact]
    public async Task GetPortfoliosAsync_Should_MapPortfolioAndStrategyData()
    {
        var timestamp = DateTime.UtcNow;
        var filePath = Path.Combine(_testDir, "portfolio_status.json");
        File.WriteAllText(filePath, JsonSerializer.Serialize(new
        {
            timestamp,
            portfolio = new
            {
                id = "portfolio-1",
                name = "Test portfolio",
                balance = 12_500m,
                equity = 12_750m,
                margin = 200m,
                freeMargin = 12_550m,
                profit = 250m
            },
            strategies = new[]
            {
                new
                {
                    id = "strategy-1",
                    name = "Momentum",
                    active = true,
                    profit = 125m,
                    totalTrades = 10,
                    lastTradeTime = timestamp.AddMinutes(-2)
                }
            }
        }));
        var (adapter, config) = CreateAdapter(filePath);
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();

        var portfolios = await adapter.GetPortfoliosAsync();
        var portfolio = await adapter.GetPortfolioAsync("portfolio-1");

        portfolios.Should().ContainSingle();
        portfolios[0].Name.Should().Be("Test portfolio");
        portfolios[0].Balance.Should().Be(12_500m);
        portfolios[0].Equity.Should().Be(12_750m);
        portfolios[0].Strategies.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new PlatformStrategy
            {
                ExternalId = "strategy-1",
                Name = "Momentum",
                IsActive = true,
                Profit = 125m,
                TotalTrades = 10,
                LastTradeTime = timestamp.AddMinutes(-2)
            });
        portfolio.Should().NotBeNull();
        (await adapter.GetPortfolioAsync("missing")).Should().BeNull();
    }

    [Fact]
    public async Task GetPortfoliosAsync_WithoutPortfolioFileData_Should_ReturnEmpty()
    {
        var (adapter, config) = CreateAdapter();
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();
        (await adapter.GetPortfoliosAsync()).Should().BeEmpty();

        var emptyPortfolioPath = Path.Combine(_testDir, "empty-portfolio.json");
        File.WriteAllText(emptyPortfolioPath, "{}");
        var (emptyAdapter, emptyConfig) = CreateAdapter(emptyPortfolioPath);
        (await emptyAdapter.ConnectAsync(emptyConfig)).Success.Should().BeTrue();

        (await emptyAdapter.GetPortfoliosAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task GetStrategiesAsync_And_GetTradesAsync_Should_RequireConnection()
    {
        var (adapter, _) = CreateAdapter();

        var getStrategies = () => adapter.GetStrategiesAsync("portfolio-1");
        var getTrades = () => adapter.GetTradesAsync("strategy-1");
        await getStrategies.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Not connected*");
        await getTrades.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Not connected*");
    }

    [Fact]
    public async Task GetTradesAsync_Should_FilterByStrategyAndDateAndMapTradeFields()
    {
        var timestamp = DateTime.UtcNow;
        var from = timestamp.AddDays(-2);
        var filePath = Path.Combine(_testDir, "portfolio_status.json");
        File.WriteAllText(filePath, "{}");
        File.WriteAllText(Path.Combine(_testDir, "trades.json"), JsonSerializer.Serialize(new
        {
            timestamp,
            trades = new object[]
            {
                new
                {
                    id = "trade-1",
                    strategyId = "strategy-1",
                    symbol = "EURUSD",
                    side = "buy",
                    volume = 0.2m,
                    openPrice = 1.08m,
                    closePrice = 1.09m,
                    stopLoss = 1.07m,
                    takeProfit = 1.10m,
                    profit = 20m,
                    commission = -1m,
                    swap = 0.5m,
                    openTime = timestamp.AddDays(-1),
                    closeTime = timestamp,
                    comment = "closed trade"
                },
                new
                {
                    id = "trade-2",
                    strategyId = "strategy-1",
                    symbol = "GBPUSD",
                    side = "sell",
                    volume = 0.1m,
                    openPrice = 1.27m,
                    openTime = timestamp.AddDays(-3),
                    closeTime = (DateTime?)null,
                    comment = "outside date range"
                },
                new
                {
                    id = "trade-3",
                    strategyId = "other-strategy",
                    symbol = "USDJPY",
                    side = "sell",
                    volume = 0.1m,
                    openPrice = 150m,
                    openTime = timestamp,
                    comment = "different strategy"
                }
            }
        }));
        var (adapter, config) = CreateAdapter(filePath);
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();

        var trades = await adapter.GetTradesAsync("strategy-1", from, timestamp);

        trades.Should().ContainSingle();
        trades[0].ExternalId.Should().Be("trade-1");
        trades[0].Side.Should().Be(TradeSide.Buy);
        trades[0].ClosePrice.Should().Be(1.09m);
        trades[0].Commission.Should().Be(-1m);
        trades[0].Swap.Should().Be(0.5m);
        trades[0].Timestamp.Should().Be(timestamp);
        (await adapter.GetStrategiesAsync("portfolio-1")).Should().BeEmpty();
    }

    [Fact]
    public async Task GetPortfoliosAsync_NotConnected_Should_RejectRead()
    {
        var (adapter, _) = CreateAdapter(Path.Combine(_testDir, "portfolio_status.json"));

        var read = () => adapter.GetPortfoliosAsync();

        await read.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Not connected*");
    }

    [Fact]
    public async Task GetPortfoliosAsync_PortfolioWithoutStrategies_Should_ReturnEmptyStrategyList()
    {
        var path = Path.Combine(_testDir, "portfolio_status.json");
        await File.WriteAllTextAsync(path, """{"portfolio":{"id":"account-1","name":"Test account"}}""");
        var (adapter, config) = CreateAdapter(path);
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();

        var portfolios = await adapter.GetPortfoliosAsync();

        var portfolio = portfolios.Should().ContainSingle().Which;
        portfolio.ExternalId.Should().Be("account-1");
        portfolio.Strategies.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{\"trades\":null}")]
    [InlineData("null")]
    public async Task GetTradesAsync_MissingTradeFeed_Should_ReturnEmpty(string? tradesJson)
    {
        var portfolioPath = Path.Combine(_testDir, "portfolio_status.json");
        await File.WriteAllTextAsync(portfolioPath, "{}");
        if (tradesJson is not null)
            await File.WriteAllTextAsync(Path.Combine(_testDir, "trades.json"), tradesJson);
        var (adapter, config) = CreateAdapter(portfolioPath);
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();

        var trades = await adapter.GetTradesAsync("strategy-1");

        trades.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTradesAsync_OptionalDateBounds_Should_IncludeTradesOnEachBoundary()
    {
        var portfolioPath = Path.Combine(_testDir, "portfolio_status.json");
        await File.WriteAllTextAsync(portfolioPath, "{}");
        await File.WriteAllTextAsync(Path.Combine(_testDir, "trades.json"), """
            {"trades":[
                {"id":"before","strategyId":"strategy-1","openTime":"2026-07-05T08:59:59Z"},
                {"id":"from","strategyId":"strategy-1","openTime":"2026-07-05T09:00:00Z","side":"SELL"},
                {"id":"to","strategyId":"strategy-1","openTime":"2026-07-05T10:00:00Z","side":"buy"},
                {"id":"after","strategyId":"strategy-1","openTime":"2026-07-05T10:00:01Z"},
                {"id":"unrelated","strategyId":"strategy-2","openTime":"2026-07-05T09:30:00Z"}
            ]}
            """);
        var (adapter, config) = CreateAdapter(portfolioPath);
        (await adapter.ConnectAsync(config)).Success.Should().BeTrue();
        var from = new DateTime(2026, 7, 5, 9, 0, 0, DateTimeKind.Utc);
        var to = from.AddHours(1);

        var bothBounds = await adapter.GetTradesAsync("strategy-1", from, to);
        var fromOnly = await adapter.GetTradesAsync("strategy-1", from: from);
        var toOnly = await adapter.GetTradesAsync("strategy-1", to: to);

        bothBounds.Select(trade => (trade.ExternalId, trade.Side))
            .Should().BeEquivalentTo(new[] { ("from", TradeSide.Sell), ("to", TradeSide.Buy) });
        fromOnly.Select(trade => trade.ExternalId).Should().BeEquivalentTo(["from", "to", "after"]);
        toOnly.Select(trade => trade.ExternalId).Should().BeEquivalentTo(["before", "from", "to"]);
    }

    private (Mt4Adapter Adapter, PlatformConfig Config) CreateAdapter(string? filePath = null)
    {
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = filePath
        };
        return (new Mt4Adapter(config), config);
    }
}
