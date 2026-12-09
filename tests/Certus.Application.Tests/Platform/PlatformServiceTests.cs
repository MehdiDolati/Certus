using Certus.Application.Platform;
using Certus.Application.Platform.DTOs;
using Certus.Domain.Platform.Aggregates;
using Certus.Domain.Platform.Entities;
using Certus.Domain.Platform.Enums;
using Certus.Domain.Platform.Events;
using Certus.Domain.Platform.Interfaces;
using Certus.Domain.Platform.Repositories;
using Certus.Domain.Platform.ValueObjects;
using Certus.Domain.RiskAndPortfolio.Aggregates;
using Certus.Domain.RiskAndPortfolio.Repositories;
using Certus.Domain.SharedKernel;
using Certus.Domain.Strategy.Aggregates;
using Certus.Domain.Strategy.Enums;
using Certus.Domain.Strategy.Repositories;
using Certus.Domain.Strategy.ValueObjects;
using Certus.Infrastructure.Platform;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Certus.Application.Tests.Platform;

public class PlatformServiceTests
{
    private readonly Mock<IPlatformPluginLoader> _pluginLoaderMock;
    private readonly Mock<IPlatformConnectionRepository> _connectionRepoMock;
    private readonly Mock<IPlatformDataRepository> _dataRepoMock;
    private readonly Mock<IPortfolioRepository> _portfolioRepoMock;
    private readonly Mock<IImportedTradeRepository> _tradeRepoMock;
    private readonly Mock<IFileImportService> _fileImportServiceMock;
    private readonly InMemoryConnectionStatusStore _statusStore;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IServiceScopeFactory> _scopeFactoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IStrategyMappingRepository> _strategyMappingRepoMock;
    private readonly Mock<IStrategyDefinitionRepository> _strategyRepoMock;
    private readonly PlatformService _sut;

    public PlatformServiceTests()
    {
        _pluginLoaderMock = new Mock<IPlatformPluginLoader>();
        _connectionRepoMock = new Mock<IPlatformConnectionRepository>();
        _dataRepoMock = new Mock<IPlatformDataRepository>();
        _portfolioRepoMock = new Mock<IPortfolioRepository>();
        _tradeRepoMock = new Mock<IImportedTradeRepository>();
        _fileImportServiceMock = new Mock<IFileImportService>();
        _statusStore = new InMemoryConnectionStatusStore();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _scopeFactoryMock = new Mock<IServiceScopeFactory>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _strategyMappingRepoMock = new Mock<IStrategyMappingRepository>();
        _strategyRepoMock = new Mock<IStrategyDefinitionRepository>();

        _sut = CreateService(_statusStore);
    }

    [Fact]
    public async Task ConnectAsync_Should_Create_Connection_When_Plugin_Exists()
    {
        // Arrange
        var pluginMock = new Mock<IPlatformPlugin>();
        var adapterMock = new Mock<IPlatformAdapter>();

        pluginMock.Setup(p => p.SupportedPlatforms).Returns(new[] { "metatrader4" });
        pluginMock.Setup(p => p.CreateAdapter(It.IsAny<PlatformConfig>())).Returns(adapterMock.Object);
        pluginMock.Setup(p => p.PluginName).Returns("MetaTrader 4");

        adapterMock.Setup(a => a.ConnectAsync(It.IsAny<PlatformConfig>()))
            .ReturnsAsync(new PlatformConnectionResult { Success = true, ConnectedAt = DateTime.UtcNow });

        _pluginLoaderMock.Setup(l => l.GetPluginForPlatform("metatrader4")).Returns(pluginMock.Object);
        _connectionRepoMock.Setup(r => r.GetByPlatformAndPathAsync("metatrader4", @"C:\MT4\Data\portfolio.json"))
            .ReturnsAsync(new List<PlatformConnection>());
        _connectionRepoMock.Setup(r => r.AddAsync(It.IsAny<PlatformConnection>())).Returns(Task.CompletedTask);

        var request = new ConnectPlatformRequest
        {
            PlatformId = "metatrader4",
            FilePath = @"C:\MT4\Data\portfolio.json"
        };

        // Act
        var result = await _sut.ConnectAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.PlatformId.Should().Be("metatrader4");
        result.PlatformName.Should().Be("MetaTrader 4");
        result.Status.Should().Be(PlatformConnectionStatus.Connected);
        _connectionRepoMock.Verify(r => r.AddAsync(It.IsAny<PlatformConnection>()), Times.Once);
    }

    [Fact]
    public async Task ConnectAsync_Should_Throw_When_No_Plugin_Found()
    {
        _pluginLoaderMock.Setup(l => l.GetPluginForPlatform("unknown")).Returns((IPlatformPlugin?)null);

        var request = new ConnectPlatformRequest { PlatformId = "unknown" };

        var act = () => _sut.ConnectAsync(request);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*No plugin found*");
    }

    [Fact]
    public async Task ConnectAsync_Should_Throw_When_Adapter_Rejects_Connection()
    {
        var plugin = new Mock<IPlatformPlugin>();
        var adapter = new Mock<IPlatformAdapter>();
        plugin.Setup(value => value.CreateAdapter(It.IsAny<PlatformConfig>()))
            .Returns(adapter.Object);
        adapter.Setup(value => value.ConnectAsync(It.IsAny<PlatformConfig>()))
            .ReturnsAsync(new PlatformConnectionResult
            {
                Success = false,
                ErrorMessage = "invalid configuration"
            });
        _pluginLoaderMock.Setup(loader => loader.GetPluginForPlatform("metatrader4"))
            .Returns(plugin.Object);

        var act = () => _sut.ConnectAsync(new ConnectPlatformRequest
        {
            PlatformId = "metatrader4"
        });

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Failed to connect: invalid configuration*");
        _connectionRepoMock.Verify(repository => repository.AddAsync(It.IsAny<PlatformConnection>()), Times.Never);
    }

    [Fact]
    public async Task ConnectAsync_WithFileWatcher_Should_HandleOnlyMatchingConnectionEvents()
    {
        var plugin = new Mock<IPlatformPlugin>();
        var adapter = new Mock<IPlatformAdapter>();
        plugin.Setup(value => value.PluginName).Returns("MetaTrader 4");
        plugin.Setup(value => value.CreateAdapter(It.IsAny<PlatformConfig>()))
            .Returns(adapter.Object);
        adapter.Setup(value => value.ConnectAsync(It.IsAny<PlatformConfig>()))
            .ReturnsAsync(new PlatformConnectionResult { Success = true });
        _pluginLoaderMock.Setup(loader => loader.GetPluginForPlatform("metatrader4"))
            .Returns(plugin.Object);
        _connectionRepoMock.Setup(repository => repository.GetByPlatformAndPathAsync(
                "metatrader4",
                It.IsAny<string>()))
            .ReturnsAsync(new List<PlatformConnection>());

        PlatformConnection? createdConnection = null;
        _connectionRepoMock.Setup(repository => repository.AddAsync(It.IsAny<PlatformConnection>()))
            .Callback<PlatformConnection>(connection => createdConnection = connection)
            .Returns(Task.CompletedTask);
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid id) => createdConnection?.Id == id ? createdConnection : null);

        using var provider = new ServiceCollection()
            .AddSingleton<IPlatformService>(_sut)
            .BuildServiceProvider();
        _scopeFactoryMock.SetupSequence(factory => factory.CreateScope())
            .Returns(() => provider.GetRequiredService<IServiceScopeFactory>().CreateScope())
            .Throws<InvalidOperationException>();

        var filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "portfolio_status.json");
        var result = await _sut.ConnectAsync(new ConnectPlatformRequest
        {
            PlatformId = "metatrader4",
            FilePath = filePath,
            UseFileWatcher = true
        });

        var unrelatedEvent = new FileImportEventArgs
        {
            ConnectionId = Guid.NewGuid(),
            FilePath = filePath
        };
        _fileImportServiceMock.Raise(service => service.FileChanged += null, this, unrelatedEvent);
        _statusStore.Get(result.Id).LastDataReceivedAt.Should().BeNull();

        var matchingEvent = new FileImportEventArgs
        {
            ConnectionId = result.Id,
            FilePath = filePath
        };
        _fileImportServiceMock.Raise(service => service.FileChanged += null, this, matchingEvent);
        _fileImportServiceMock.Raise(service => service.FileChanged += null, this, matchingEvent);

        _statusStore.Get(result.Id).LastDataReceivedAt.Should().NotBeNull();
        _fileImportServiceMock.Verify(service => service.StartWatchingDirectory(
            result.Id,
            Path.GetDirectoryName(filePath)!,
            It.Is<string[]>(patterns => patterns.Contains("portfolio_status.json"))), Times.Once);
        _fileImportServiceMock.Verify(service => service.StartWatchingFile(
            result.Id,
            Path.Combine(Path.GetDirectoryName(filePath)!, "trades.json"),
            "trades"), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConnectAsync_WithExistingDirectory_Should_WatchThatDirectoryForNewOrReusedConnection(
        bool reuseConnection)
    {
        var directory = Directory.CreateTempSubdirectory("certus-platform-watch-");
        try
        {
            const string platformId = "metatrader4";
            var config = new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = directory.FullName,
                UseFileWatcher = true
            };
            var existing = PlatformConnection.Create(platformId, "MetaTrader 4", config);
            _statusStore.Set(existing.Id, ConnectionStatus.Disconnected.WithConnected());
            _connectionRepoMock.Setup(r => r.GetByPlatformAndPathAsync(platformId, directory.FullName))
                .ReturnsAsync(reuseConnection ? new[] { existing } : Array.Empty<PlatformConnection>());
            _fileImportServiceMock.Setup(service => service.IsWatching(existing.Id)).Returns(false);

            var plugin = new Mock<IPlatformPlugin>();
            var adapter = new Mock<IPlatformAdapter>();
            plugin.Setup(p => p.PluginName).Returns("MetaTrader 4");
            plugin.Setup(p => p.CreateAdapter(It.IsAny<PlatformConfig>())).Returns(adapter.Object);
            adapter.Setup(a => a.ConnectAsync(It.IsAny<PlatformConfig>()))
                .ReturnsAsync(new PlatformConnectionResult { Success = true });
            _pluginLoaderMock.Setup(loader => loader.GetPluginForPlatform(platformId)).Returns(plugin.Object);

            var result = await _sut.ConnectAsync(new ConnectPlatformRequest
            {
                PlatformId = platformId,
                FilePath = directory.FullName,
                UseFileWatcher = true
            });

            result.Status.Should().Be(PlatformConnectionStatus.Connected);
            if (reuseConnection)
            {
                result.Id.Should().Be(existing.Id);
                _connectionRepoMock.Verify(r => r.AddAsync(It.IsAny<PlatformConnection>()), Times.Never);
            }
            else
            {
                _connectionRepoMock.Verify(r => r.AddAsync(It.Is<PlatformConnection>(c => c.Id == result.Id)), Times.Once);
            }

            _fileImportServiceMock.Verify(service => service.StartWatchingDirectory(
                result.Id, directory.FullName,
                It.Is<string[]>(patterns => patterns.SequenceEqual(new[] { "portfolio_status.json" }))), Times.Once);
            _fileImportServiceMock.Verify(service => service.StartWatchingFile(
                result.Id, Path.Combine(directory.FullName, "trades.json"), "trades"), Times.Once);
        }
        finally
        {
            directory.Delete();
        }
    }

    [Fact]
    public async Task DisconnectAsync_Should_Stop_Watching_And_Update_Status_Store()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);
        _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected());

        await _sut.DisconnectAsync(connection.Id);

        _fileImportServiceMock.Verify(f => f.StopWatching(connection.Id), Times.Once);
        _statusStore.Get(connection.Id).State.Should().Be(PlatformConnectionStatus.Disconnected);
    }

    [Fact]
    public async Task GetConnectionsAsync_Should_Return_All_Connections()
    {
        var connections = new List<PlatformConnection>
        {
            CreateConnection(),
            CreateConnection()
        };
        _connectionRepoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(connections);

        var result = await _sut.GetConnectionsAsync();

        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetConnectionsAndDashboard_Should_ContinueWhenStatusStoreThrowsDuringStalenessCheck()
    {
        var connection = CreateConnection();
        var statusStore = new Mock<IConnectionStatusStore>();
        statusStore.SetupSequence(store => store.Get(connection.Id))
            .Throws<InvalidOperationException>()
            .Returns(ConnectionStatus.Disconnected)
            .Throws<InvalidOperationException>()
            .Returns(ConnectionStatus.Disconnected)
            .Throws<InvalidOperationException>()
            .Returns(ConnectionStatus.Disconnected)
            .Returns(ConnectionStatus.Disconnected);
        _connectionRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync([connection]);
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _tradeRepoMock.Setup(repository => repository.GetCountByStrategyAsync(Guid.Empty))
            .ReturnsAsync(0);
        _tradeRepoMock.Setup(repository => repository.GetTotalPnLByStrategyAsync(Guid.Empty))
            .ReturnsAsync(0m);
        _portfolioRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync(new List<Portfolio>());

        var service = CreateService(statusStore.Object);

        (await service.GetConnectionsAsync()).Should().ContainSingle();
        (await service.GetConnectionAsync(connection.Id)).Should().NotBeNull();
        (await service.GetDashboardAsync()).TotalConnections.Should().Be(1);
    }

    [Theory]
    [InlineData("My Portfolio", "My Portfolio")]
    [InlineData(null, "Main Account")]
    public async Task ImportPortfolioAsync_Should_Create_Portfolio_From_Platform_Data(
        string? portfolioName, string expectedName)
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var platformPortfolio = new PlatformPortfolio
        {
            ExternalId = "MT4_12345",
            Name = "Main Account",
            Balance = 100000m,
            Equity = 102500m,
            Strategies = new List<PlatformStrategy>
            {
                new() { ExternalId = "EA_01", Name = "Momentum", IsActive = true }
            }
        };
        _dataRepoMock.Setup(r => r.GetLatestPortfolioSnapshotAsync(connection.Id, "MT4_12345"))
            .ReturnsAsync(platformPortfolio);
        _portfolioRepoMock.Setup(r => r.AddAsync(It.IsAny<Portfolio>())).Returns(Task.CompletedTask);

        var result = await _sut.ImportPortfolioAsync(connection.Id, "MT4_12345", portfolioName);

        result.Should().NotBeNull();
        result!.ExternalId.Should().Be("MT4_12345");
        result.Name.Should().Be("Main Account");
        result.CertusPortfolioId.Should().NotBeNull();
        result.Strategies.Should().HaveCount(1);
        _portfolioRepoMock.Verify(r => r.AddAsync(It.Is<Portfolio>(portfolio =>
            portfolio.Id == result.CertusPortfolioId && portfolio.Name == expectedName
            && portfolio.PlatformConnectionId == connection.Id
            && portfolio.ExternalPortfolioId == platformPortfolio.ExternalId)), Times.Once);
    }

    [Fact]
    public async Task ImportPortfolioAsync_Should_Return_Null_When_No_Data()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);
        _dataRepoMock.Setup(r => r.GetLatestPortfolioSnapshotAsync(connection.Id, "MT4_99999"))
            .ReturnsAsync((PlatformPortfolio?)null);

        var result = await _sut.ImportPortfolioAsync(connection.Id, "MT4_99999");

        result.Should().BeNull();
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Import_New_Trades()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var trades = new List<PlatformTrade>
        {
            new()
            {
                ExternalId = "12345",
                StrategyExternalId = "EA_01",
                Symbol = "EURUSD",
                Side = TradeSide.Buy,
                Volume = 0.1m,
                OpenPrice = 1.085m,
                Profit = 25m,
                OpenTime = DateTime.UtcNow.AddHours(-1)
            }
        };
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, "EA_01"))
            .ReturnsAsync(trades);
        _tradeRepoMock.Setup(r => r.GetByExternalIdAsync("12345"))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(r => r.AddAsync(It.IsAny<ImportedTrade>())).Returns(Task.CompletedTask);

        var strategyId = Guid.NewGuid();
        _strategyMappingRepoMock
            .Setup(r => r.GetByConnectionAndExternalIdAsync(connection.Id, "EA_01"))
            .ReturnsAsync(new StrategyMapping(Guid.NewGuid(), connection.Id, "EA_01", strategyId));

        var result = await _sut.ImportTradesAsync(connection.Id, "EA_01");

        result.TradesImported.Should().Be(1);
        result.TotalPnL.Should().Be(25m);
        _tradeRepoMock.Verify(r => r.AddAsync(It.IsAny<ImportedTrade>()), Times.Once);
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Skip_Existing_Trades()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var trades = new List<PlatformTrade>
        {
            new() { ExternalId = "12345", StrategyExternalId = "EA_01" }
        };
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, "EA_01"))
            .ReturnsAsync(trades);
        _tradeRepoMock.Setup(r => r.GetByExternalIdAsync("12345"))
            .ReturnsAsync(new ImportedTrade { ExternalId = "12345", StrategyId = Guid.NewGuid() });

        var result = await _sut.ImportTradesAsync(connection.Id, "EA_01");

        result.TradesSkipped.Should().Be(1);
        result.TradesImported.Should().Be(0);
    }

    [Fact]
    public async Task ImportTradesAsync_Should_BackfillMissingStrategyOnExistingTrade()
    {
        var connection = CreateConnection();
        var existingTrade = new ImportedTrade
        {
            ExternalId = "12345",
            StrategyId = Guid.Empty
        };
        var strategyId = Guid.NewGuid();
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _dataRepoMock.Setup(repository => repository.GetTradesByStrategyAsync(connection.Id, "EA-1"))
            .ReturnsAsync([
                new PlatformTrade { ExternalId = existingTrade.ExternalId, StrategyExternalId = "EA-1" }
            ]);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync(existingTrade.ExternalId))
            .ReturnsAsync(existingTrade);
        _strategyMappingRepoMock.Setup(repository =>
                repository.GetByConnectionAndExternalIdAsync(connection.Id, "EA-1"))
            .ReturnsAsync(new StrategyMapping(Guid.NewGuid(), connection.Id, "EA-1", strategyId));

        var result = await _sut.ImportTradesAsync(connection.Id, "EA-1");

        result.TradesSkipped.Should().Be(1);
        result.TradesImported.Should().Be(0);
        existingTrade.StrategyId.Should().Be(strategyId);
        _tradeRepoMock.Verify(repository => repository.Update(existingTrade), Times.Once);
        _tradeRepoMock.Verify(repository => repository.AddAsync(It.IsAny<ImportedTrade>()), Times.Never);
        _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ImportTradesAsync_Should_ReportErrorAndContinueWhenTradeLookupFails()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _dataRepoMock.Setup(repository => repository.GetTradesByStrategyAsync(connection.Id, "EA-1"))
            .ReturnsAsync([
                new PlatformTrade { ExternalId = "failed-lookup", StrategyExternalId = "EA-1" }
            ]);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("failed-lookup"))
            .ThrowsAsync(new InvalidOperationException("repository unavailable"));

        var result = await _sut.ImportTradesAsync(connection.Id, "EA-1");

        result.TradesImported.Should().Be(0);
        result.Errors.Should().ContainSingle()
            .Which.Should().Contain("Trade failed-lookup: repository unavailable");
        _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task GetDashboardAsync_Should_Return_Correct_Stats()
    {
        var connections = new List<PlatformConnection> { CreateConnection() };
        _connectionRepoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(connections);
        _tradeRepoMock.Setup(r => r.GetCountByStrategyAsync(Guid.Empty)).ReturnsAsync(10);
        _tradeRepoMock.Setup(r => r.GetTotalPnLByStrategyAsync(Guid.Empty)).ReturnsAsync(500m);
        _portfolioRepoMock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Domain.RiskAndPortfolio.Aggregates.Portfolio>());

        var result = await _sut.GetDashboardAsync();

        result.TotalConnections.Should().Be(1);
        result.ActiveConnections.Should().Be(0); // Connection is in Disconnected state
        result.TotalTrades.Should().Be(10);
        result.TotalPnL.Should().Be(500m);
    }

    [Fact]
    public async Task GetDashboardAsync_Should_CountConnectedConnectionsAndManagedPortfolios()
    {
        var configWithoutFile = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json
        };
        var connected = PlatformConnection.Create("metatrader4", "MetaTrader 4", configWithoutFile);
        var disconnected = PlatformConnection.Create(
            "metatrader4",
            "MetaTrader 4",
            new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json
            });
        _statusStore.Set(connected.Id, ConnectionStatus.Disconnected.WithConnected());
        var managedPortfolio = new Portfolio(
            Guid.NewGuid(),
            "Managed",
            0,
            0,
            new Money(1_000m, Currency.USD));
        managedPortfolio.SetPlatformReference(connected.Id, "external-1");
        var manualPortfolio = new Portfolio(
            Guid.NewGuid(),
            "Manual",
            0,
            0,
            new Money(2_000m, Currency.USD));
        _connectionRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync([connected, disconnected]);
        _tradeRepoMock.Setup(repository => repository.GetCountByStrategyAsync(Guid.Empty))
            .ReturnsAsync(0);
        _tradeRepoMock.Setup(repository => repository.GetTotalPnLByStrategyAsync(Guid.Empty))
            .ReturnsAsync(0m);
        _portfolioRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync([managedPortfolio, manualPortfolio]);

        var result = await _sut.GetDashboardAsync();

        result.ActiveConnections.Should().Be(1);
        result.TotalPortfolios.Should().Be(1);
    }

    [Fact]
    public async Task GetConnectionAsync_Should_Return_Null_When_Not_Found()
    {
        _connectionRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Domain.Platform.Aggregates.PlatformConnection?)null);

        var result = await _sut.GetConnectionAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [Fact]
    public async Task GetConnectionAsync_Should_MapExistingConnection()
    {
        var connection = CreateConnection();
        var status = ConnectionStatus.Disconnected.WithConnected().WithLastDataReceived();
        _statusStore.Set(connection.Id, status);
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);

        var result = await _sut.GetConnectionAsync(connection.Id);

        result.Should().NotBeNull();
        result!.Id.Should().Be(connection.Id);
        result.PlatformName.Should().Be(connection.PlatformName);
        result.LastDataReceivedAt.Should().Be(status.LastDataReceivedAt!.Value.ToLocalTime());
        result.LastDataReceivedAt!.Value.Kind.Should().Be(DateTimeKind.Local);
    }

    [Fact]
    public async Task GetStatusAsync_Should_Throw_When_Not_Found()
    {
        _connectionRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Domain.Platform.Aggregates.PlatformConnection?)null);

        var act = () => _sut.GetStatusAsync(Guid.NewGuid());
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetStatusAsync_Should_ReturnCurrentConnectionStatus()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected());

        var result = await _sut.GetStatusAsync(connection.Id);

        result.ConnectionId.Should().Be(connection.Id);
        result.PlatformName.Should().Be(connection.PlatformName);
        result.Status.Should().Be(PlatformConnectionStatus.Connected);
        result.IsConnected.Should().BeTrue();
    }

    [Fact]
    public async Task GetStrategiesAsync_Should_MapLatestStrategySnapshots()
    {
        var connectionId = Guid.NewGuid();
        var timestamp = DateTime.UtcNow;
        _dataRepoMock.Setup(repository =>
                repository.GetLatestStrategySnapshotsAsync(connectionId, "portfolio-1"))
            .ReturnsAsync([
                new PlatformStrategy
                {
                    ExternalId = "strategy-1",
                    Name = "Momentum",
                    IsActive = true,
                    Profit = 125m,
                    TotalTrades = 10,
                    WinningTrades = 7,
                    LosingTrades = 3,
                    LastTradeTime = timestamp.AddMinutes(-1),
                    Timestamp = timestamp
                }
            ]);

        var result = await _sut.GetStrategiesAsync(connectionId, "portfolio-1");

        result.Should().ContainSingle().Which.Should().BeEquivalentTo(new PlatformStrategyDto
        {
            ExternalId = "strategy-1",
            Name = "Momentum",
            IsActive = true,
            Profit = 125m,
            TotalTrades = 10,
            WinningTrades = 7,
            LosingTrades = 3,
            LastTradeTime = timestamp.AddMinutes(-1),
            Timestamp = timestamp
        });
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Throw_When_Connection_Not_Found()
    {
        _connectionRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Domain.Platform.Aggregates.PlatformConnection?)null);

        var act = () => _sut.ImportTradesAsync(Guid.NewGuid(), "EA_01");
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Filter_By_Date()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var now = DateTime.UtcNow;
        var trades = new List<PlatformTrade>
        {
            new() { ExternalId = "1", StrategyExternalId = "EA_01", OpenTime = now.AddDays(-10) },
            new() { ExternalId = "2", StrategyExternalId = "EA_01", OpenTime = now.AddDays(-2) },
            new() { ExternalId = "3", StrategyExternalId = "EA_01", OpenTime = now }
        };
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, "EA_01"))
            .ReturnsAsync(trades);
        _tradeRepoMock.Setup(r => r.GetByExternalIdAsync(It.IsAny<string>()))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(r => r.AddAsync(It.IsAny<ImportedTrade>())).Returns(Task.CompletedTask);

        var strategyId = Guid.NewGuid();
        _strategyMappingRepoMock
            .Setup(r => r.GetByConnectionAndExternalIdAsync(connection.Id, "EA_01"))
            .ReturnsAsync(new StrategyMapping(Guid.NewGuid(), connection.Id, "EA_01", strategyId));

        var result = await _sut.ImportTradesAsync(connection.Id, "EA_01",
            from: now.AddDays(-5), to: now.AddDays(-1));

        result.TradesImported.Should().Be(1); // Only trade "2" falls in range
    }

    [Fact]
    public async Task ImportTradesAsync_WithDateWindowExcludingAllRows_Should_NotImportOrSave()
    {
        const string strategyExternalId = "EA_01";
        var connection = CreateConnection();
        var from = new DateTime(2024, 1, 5, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(5);
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, strategyExternalId))
            .ReturnsAsync([
                new PlatformTrade { ExternalId = "before-window", StrategyExternalId = strategyExternalId, OpenTime = from.AddDays(-1) },
                new PlatformTrade { ExternalId = "after-window", StrategyExternalId = strategyExternalId, OpenTime = to.AddDays(1) }
            ]);

        var result = await _sut.ImportTradesAsync(connection.Id, strategyExternalId, from, to);

        result.TradesImported.Should().Be(0);
        result.TradesSkipped.Should().Be(0);
        result.TotalPnL.Should().Be(0m);
        result.EarliestTrade.Should().BeNull();
        result.LatestTrade.Should().BeNull();
        result.Errors.Should().BeEmpty();
        _tradeRepoMock.Verify(r => r.GetByExternalIdAsync(It.IsAny<string>()), Times.Never);
        _tradeRepoMock.Verify(r => r.AddAsync(It.IsAny<ImportedTrade>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ImportPortfolioAsync_Should_Throw_When_Connection_Not_Found()
    {
        _connectionRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Domain.Platform.Aggregates.PlatformConnection?)null);

        var act = () => _sut.ImportPortfolioAsync(Guid.NewGuid(), "MT4_123");
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task DisconnectAsync_Should_Throw_When_Connection_Not_Found()
    {
        _connectionRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Domain.Platform.Aggregates.PlatformConnection?)null);

        var act = () => _sut.DisconnectAsync(Guid.NewGuid());
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ConnectAsync_Should_Return_Existing_Connection_When_Same_Platform_And_Path()
    {
        // Arrange
        var existingConnection = CreateConnection();
        _statusStore.Set(existingConnection.Id, ConnectionStatus.Disconnected.WithConnected());

        var pluginMock = new Mock<IPlatformPlugin>();
        pluginMock.Setup(p => p.SupportedPlatforms).Returns(new[] { "metatrader4" });
        pluginMock.Setup(p => p.PluginName).Returns("MetaTrader 4");

        _pluginLoaderMock.Setup(l => l.GetPluginForPlatform("metatrader4")).Returns(pluginMock.Object);
        _connectionRepoMock.Setup(r => r.GetByPlatformAndPathAsync("metatrader4", @"C:\MT4\Data\portfolio.json"))
            .ReturnsAsync(new List<PlatformConnection> { existingConnection });

        var request = new ConnectPlatformRequest
        {
            PlatformId = "metatrader4",
            FilePath = @"C:\MT4\Data\portfolio.json"
        };

        // Act
        var result = await _sut.ConnectAsync(request);

        // Assert
        result.Id.Should().Be(existingConnection.Id);
        _connectionRepoMock.Verify(r => r.AddAsync(It.IsAny<PlatformConnection>()), Times.Never);
    }

    [Fact]
    public async Task ConnectAsync_Should_Create_New_Connection_When_No_Match_Exists()
    {
        // Arrange
        var pluginMock = new Mock<IPlatformPlugin>();
        var adapterMock = new Mock<IPlatformAdapter>();

        pluginMock.Setup(p => p.SupportedPlatforms).Returns(new[] { "metatrader4" });
        pluginMock.Setup(p => p.CreateAdapter(It.IsAny<PlatformConfig>())).Returns(adapterMock.Object);
        pluginMock.Setup(p => p.PluginName).Returns("MetaTrader 4");

        adapterMock.Setup(a => a.ConnectAsync(It.IsAny<PlatformConfig>()))
            .ReturnsAsync(new PlatformConnectionResult { Success = true, ConnectedAt = DateTime.UtcNow });

        _pluginLoaderMock.Setup(l => l.GetPluginForPlatform("metatrader4")).Returns(pluginMock.Object);
        _connectionRepoMock.Setup(r => r.GetByPlatformAndPathAsync("metatrader4", @"C:\MT4\Data\portfolio.json"))
            .ReturnsAsync(new List<PlatformConnection>());
        _connectionRepoMock.Setup(r => r.AddAsync(It.IsAny<PlatformConnection>())).Returns(Task.CompletedTask);

        var request = new ConnectPlatformRequest
        {
            PlatformId = "metatrader4",
            FilePath = @"C:\MT4\Data\portfolio.json"
        };

        // Act
        var result = await _sut.ConnectAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.Status.Should().Be(PlatformConnectionStatus.Connected);
        _connectionRepoMock.Verify(r => r.AddAsync(It.IsAny<PlatformConnection>()), Times.Once);
    }

    [Fact]
    public async Task ConnectAsync_Should_Reconnect_Existing_Disconnected_Connection()
    {
        // Arrange
        var existingConnection = CreateConnection();
        _statusStore.Set(existingConnection.Id, ConnectionStatus.Disconnected);

        var pluginMock = new Mock<IPlatformPlugin>();
        var adapterMock = new Mock<IPlatformAdapter>();

        pluginMock.Setup(p => p.SupportedPlatforms).Returns(new[] { "metatrader4" });
        pluginMock.Setup(p => p.CreateAdapter(It.IsAny<PlatformConfig>())).Returns(adapterMock.Object);
        pluginMock.Setup(p => p.PluginName).Returns("MetaTrader 4");

        adapterMock.Setup(a => a.ConnectAsync(It.IsAny<PlatformConfig>()))
            .ReturnsAsync(new PlatformConnectionResult { Success = true, ConnectedAt = DateTime.UtcNow });

        _pluginLoaderMock.Setup(l => l.GetPluginForPlatform("metatrader4")).Returns(pluginMock.Object);
        _connectionRepoMock.Setup(r => r.GetByPlatformAndPathAsync("metatrader4", @"C:\MT4\Data\portfolio.json"))
            .ReturnsAsync(new List<PlatformConnection> { existingConnection });

        var request = new ConnectPlatformRequest
        {
            PlatformId = "metatrader4",
            FilePath = @"C:\MT4\Data\portfolio.json"
        };

        // Act
        var result = await _sut.ConnectAsync(request);

        // Assert
        result.Id.Should().Be(existingConnection.Id);
        result.Status.Should().Be(PlatformConnectionStatus.Connected);
        _statusStore.Get(existingConnection.Id).State.Should().Be(PlatformConnectionStatus.Connected);
        _connectionRepoMock.Verify(r => r.AddAsync(It.IsAny<PlatformConnection>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetDashboardAsync_Should_Detect_Stale_Connection(bool configureFilePath)
    {
        var directory = Directory.CreateTempSubdirectory("certus-platform-stale-");
        try
        {
            var portfolioFile = Path.Combine(directory.FullName, "portfolio_status.json");
            File.WriteAllText(portfolioFile, "{}");
            File.SetLastWriteTimeUtc(portfolioFile, DateTime.UtcNow.AddMinutes(-5));

            var config = new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = configureFilePath ? portfolioFile : directory.FullName,
                StaleThresholdSeconds = 60
            };
            var connection = PlatformConnection.Create("metatrader4", "MetaTrader 4", config);
            _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected());

            _connectionRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<PlatformConnection> { connection });
            _tradeRepoMock.Setup(r => r.GetCountByStrategyAsync(Guid.Empty)).ReturnsAsync(0);
            _tradeRepoMock.Setup(r => r.GetTotalPnLByStrategyAsync(Guid.Empty)).ReturnsAsync(0m);
            _portfolioRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<Domain.RiskAndPortfolio.Aggregates.Portfolio>());

            var result = await _sut.GetDashboardAsync();

            result.Connections.Should().HaveCount(1);
            result.Connections[0].Status.Should().Be(PlatformConnectionStatus.Error);
            result.Connections[0].ErrorMessage.Should().Contain("stale");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task GetDashboardAsync_Should_Detect_Missing_File()
    {
        // Arrange - use a non-existent file path
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = @"C:\NonExistent_FakePath_12345\portfolio_status.json"
        };
        var connection = PlatformConnection.Create("metatrader4", "MetaTrader 4", config);
        _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected());
        _fileImportServiceMock.Setup(f => f.IsWatching(connection.Id)).Returns(true);

        _connectionRepoMock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<PlatformConnection> { connection });
        _tradeRepoMock.Setup(r => r.GetCountByStrategyAsync(Guid.Empty)).ReturnsAsync(0);
        _tradeRepoMock.Setup(r => r.GetTotalPnLByStrategyAsync(Guid.Empty)).ReturnsAsync(0m);
        _portfolioRepoMock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Domain.RiskAndPortfolio.Aggregates.Portfolio>());

        // Act
        var result = await _sut.GetDashboardAsync();

        // Assert
        result.Connections[0].Status.Should().Be(PlatformConnectionStatus.Error);
        result.Connections[0].ErrorMessage.Should().Contain("not found");
    }

    [Fact]
    public async Task GetDashboardAsync_Should_Not_Mark_Fresh_Connection_As_Stale()
    {
        // Arrange - create a temp dir with portfolio_status.json
        var tempDir = Path.Combine(Path.GetTempPath(), $"certus_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var portfolioFile = Path.Combine(tempDir, "portfolio_status.json");
        File.WriteAllText(portfolioFile, "{}");

        try
        {
            var config = new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = tempDir
            };
            var connection = PlatformConnection.Create("metatrader4", "MetaTrader 4", config);
            _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected());
            _fileImportServiceMock.Setup(f => f.IsWatching(connection.Id)).Returns(true);
            _fileImportServiceMock.Setup(f => f.GetLastModifiedTime(connection.Id))
                .Returns(DateTime.UtcNow.AddSeconds(-5)); // 5s ago, threshold is 10s

            _connectionRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<PlatformConnection> { connection });
            _tradeRepoMock.Setup(r => r.GetCountByStrategyAsync(Guid.Empty)).ReturnsAsync(0);
            _tradeRepoMock.Setup(r => r.GetTotalPnLByStrategyAsync(Guid.Empty)).ReturnsAsync(0m);
            _portfolioRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<Domain.RiskAndPortfolio.Aggregates.Portfolio>());

            // Act
            var result = await _sut.GetDashboardAsync();

            // Assert
            result.Connections[0].Status.Should().Be(PlatformConnectionStatus.Connected);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task GetDashboardAsync_Should_Check_Staleness_Even_When_Not_Watching()
    {
        // Arrange - use a real temp file
        var tempDir = Path.Combine(Path.GetTempPath(), $"certus_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var portfolioFile = Path.Combine(tempDir, "portfolio_status.json");
        File.WriteAllText(portfolioFile, "{}");

        try
        {
            var config = new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = tempDir
            };
            var connection = PlatformConnection.Create("metatrader4", "MetaTrader 4", config);
            _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected());
            _fileImportServiceMock.Setup(f => f.IsWatching(connection.Id)).Returns(false);

            _connectionRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<PlatformConnection> { connection });
            _tradeRepoMock.Setup(r => r.GetCountByStrategyAsync(Guid.Empty)).ReturnsAsync(0);
            _tradeRepoMock.Setup(r => r.GetTotalPnLByStrategyAsync(Guid.Empty)).ReturnsAsync(0m);
            _portfolioRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<Domain.RiskAndPortfolio.Aggregates.Portfolio>());

            // Act
            var result = await _sut.GetDashboardAsync();

            // Assert - file exists and is fresh, so should stay Connected
            result.Connections[0].Status.Should().Be(PlatformConnectionStatus.Connected);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task GetDashboardAsync_Should_Recover_When_File_Returns()
    {
        // Arrange - create a temp dir with portfolio file
        var tempDir = Path.Combine(Path.GetTempPath(), $"certus_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var portfolioFile = Path.Combine(tempDir, "portfolio_status.json");
        File.WriteAllText(portfolioFile, "{}");

        try
        {
            var config = new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = tempDir
                // Default threshold 10s, file was just created so it's fresh
            };
            var connection = PlatformConnection.Create("metatrader4", "MetaTrader 4", config);
            // Start in Error state (file was previously missing/stale)
            _statusStore.Set(connection.Id, ConnectionStatus.Disconnected.WithConnected().WithError("Previously stale"));

            _connectionRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<PlatformConnection> { connection });
            _tradeRepoMock.Setup(r => r.GetCountByStrategyAsync(Guid.Empty)).ReturnsAsync(0);
            _tradeRepoMock.Setup(r => r.GetTotalPnLByStrategyAsync(Guid.Empty)).ReturnsAsync(0m);
            _portfolioRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<Domain.RiskAndPortfolio.Aggregates.Portfolio>());

            // Act
            var result = await _sut.GetDashboardAsync();

            // Assert - file exists and is fresh, should recover
            result.Connections[0].Status.Should().Be(PlatformConnectionStatus.Connected);
            result.Connections[0].ErrorMessage.Should().BeNull();
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Create_Strategy_And_Mapping_When_None_Exists()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var strategyId = Guid.NewGuid();
        var strategyDef = new StrategyDefinition(strategyId, "EA_01", new StrategyType(StrategyCategory.Custom, "ExpertAdvisor"), 0);

        _strategyMappingRepoMock
            .Setup(r => r.GetByConnectionAndExternalIdAsync(connection.Id, "EA_01"))
            .ReturnsAsync((StrategyMapping?)null);
        _strategyRepoMock
            .Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<StrategyDefinition>());
        _strategyRepoMock
            .Setup(r => r.AddAsync(It.IsAny<StrategyDefinition>()))
            .Returns(Task.CompletedTask);
        _strategyRepoMock
            .Setup(r => r.SaveChangesAsync())
            .ReturnsAsync(1);
        _strategyMappingRepoMock
            .Setup(r => r.AddAsync(It.IsAny<StrategyMapping>()))
            .Returns(Task.CompletedTask);

        var trades = new List<PlatformTrade>
        {
            new()
            {
                ExternalId = "12345",
                StrategyExternalId = "EA_01",
                Symbol = "EURUSD",
                Side = TradeSide.Buy,
                Volume = 0.1m,
                OpenPrice = 1.085m,
                Profit = 25m,
                OpenTime = DateTime.UtcNow.AddHours(-1)
            }
        };
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, "EA_01"))
            .ReturnsAsync(trades);
        _tradeRepoMock.Setup(r => r.GetByExternalIdAsync("12345"))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(r => r.AddAsync(It.IsAny<ImportedTrade>())).Returns(Task.CompletedTask);

        var result = await _sut.ImportTradesAsync(connection.Id, "EA_01");

        result.TradesImported.Should().Be(1);
        _strategyRepoMock.Verify(r => r.AddAsync(It.IsAny<StrategyDefinition>()), Times.Once);
        _strategyMappingRepoMock.Verify(r => r.AddAsync(It.IsAny<StrategyMapping>()), Times.Once);
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Use_Existing_Mapping_When_Found()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var strategyId = Guid.NewGuid();
        var existingMapping = new StrategyMapping(Guid.NewGuid(), connection.Id, "EA_01", strategyId);

        _strategyMappingRepoMock
            .Setup(r => r.GetByConnectionAndExternalIdAsync(connection.Id, "EA_01"))
            .ReturnsAsync(existingMapping);

        var trades = new List<PlatformTrade>
        {
            new()
            {
                ExternalId = "12345",
                StrategyExternalId = "EA_01",
                Symbol = "EURUSD",
                Side = TradeSide.Buy,
                Volume = 0.1m,
                OpenPrice = 1.085m,
                Profit = 25m,
                OpenTime = DateTime.UtcNow.AddHours(-1)
            }
        };
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, "EA_01"))
            .ReturnsAsync(trades);
        _tradeRepoMock.Setup(r => r.GetByExternalIdAsync("12345"))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(r => r.AddAsync(It.IsAny<ImportedTrade>())).Returns(Task.CompletedTask);

        var result = await _sut.ImportTradesAsync(connection.Id, "EA_01");

        result.TradesImported.Should().Be(1);
        _strategyRepoMock.Verify(r => r.AddAsync(It.IsAny<StrategyDefinition>()), Times.Never);
        _strategyMappingRepoMock.Verify(r => r.AddAsync(It.IsAny<StrategyMapping>()), Times.Never);
    }

    [Fact]
    public async Task ImportTradesAsync_Should_Return_Empty_When_StrategyExternalId_Is_Empty()
    {
        var connection = CreateConnection();
        _connectionRepoMock.Setup(r => r.GetByIdAsync(connection.Id)).ReturnsAsync(connection);

        var trades = new List<PlatformTrade>
        {
            new()
            {
                ExternalId = "12345",
                StrategyExternalId = "",
                Symbol = "EURUSD",
                Side = TradeSide.Buy,
                Volume = 0.1m,
                OpenPrice = 1.085m,
                Profit = 25m,
                OpenTime = DateTime.UtcNow.AddHours(-1)
            }
        };
        _dataRepoMock.Setup(r => r.GetTradesByStrategyAsync(connection.Id, ""))
            .ReturnsAsync(trades);
        _tradeRepoMock.Setup(r => r.GetByExternalIdAsync("12345"))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(r => r.AddAsync(It.IsAny<ImportedTrade>())).Returns(Task.CompletedTask);

        var result = await _sut.ImportTradesAsync(connection.Id, "");

        result.TradesImported.Should().Be(1);
        // StrategyId should be Guid.Empty when external ID is empty
        _tradeRepoMock.Verify(r => r.AddAsync(
            It.Is<ImportedTrade>(t => t.StrategyId == Guid.Empty)), Times.Once);
        _strategyRepoMock.Verify(r => r.AddAsync(It.IsAny<StrategyDefinition>()), Times.Never);
        _strategyMappingRepoMock.Verify(r => r.AddAsync(It.IsAny<StrategyMapping>()), Times.Never);
    }

    [Fact]
    public async Task ImportFromChangeAsync_PortfolioFile_Should_CreatePortfolioFromSnapshot()
    {
        var connection = CreateConnection();
        var plugin = new Mock<IPlatformPlugin>();
        var parser = new Mock<IPlatformDataParser>();
        var snapshot = new PlatformPortfolio
        {
            ExternalId = "portfolio-1",
            Name = "Imported portfolio",
            Balance = 25_000m
        };
        const string filePath = @"C:\MT4\Data\portfolio_status.json";

        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _pluginLoaderMock.Setup(loader => loader.GetPlugin(connection.PlatformId))
            .Returns(plugin.Object);
        plugin.Setup(value => value.GetParsers()).Returns([parser.Object]);
        parser.Setup(value => value.ParsePortfolio("portfolio data")).Returns(snapshot);
        _fileImportServiceMock.Setup(service => service.ReadFileAsync(filePath))
            .ReturnsAsync("portfolio data");
        _portfolioRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync(new List<Portfolio>());
        _portfolioRepoMock.Setup(repository => repository.AddAsync(It.IsAny<Portfolio>()))
            .Returns(Task.CompletedTask);
        _unitOfWorkMock.Setup(unitOfWork => unitOfWork.SaveChangesAsync()).ReturnsAsync(1);

        await _sut.ImportFromChangeAsync(connection.Id, filePath);

        _portfolioRepoMock.Verify(repository => repository.AddAsync(
            It.Is<Portfolio>(portfolio =>
                portfolio.Name == snapshot.Name
                && portfolio.PlatformConnectionId == connection.Id
                && portfolio.ExternalPortfolioId == snapshot.ExternalId)), Times.Once);
        _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task ImportFromChangeAsync_TradesFile_Should_AddTradeAndCreateStrategyMapping()
    {
        var connection = CreateConnection();
        var plugin = new Mock<IPlatformPlugin>();
        var parser = new Mock<IPlatformDataParser>();
        const string filePath = @"C:\MT4\Data\trades.json";
        var platformTrade = new PlatformTrade
        {
            ExternalId = "trade-1",
            StrategyExternalId = "Momentum EA",
            Symbol = "EURUSD",
            Side = TradeSide.Buy,
            Volume = 0.1m,
            OpenPrice = 1.08m,
            OpenTime = DateTime.UtcNow
        };

        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _pluginLoaderMock.Setup(loader => loader.GetPlugin(connection.PlatformId))
            .Returns(plugin.Object);
        plugin.Setup(value => value.GetParsers()).Returns([parser.Object]);
        parser.Setup(value => value.ParseTrades("trade data")).Returns([platformTrade]);
        _fileImportServiceMock.Setup(service => service.ReadFileAsync(filePath))
            .ReturnsAsync("trade data");
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync(platformTrade.ExternalId))
            .ReturnsAsync((ImportedTrade?)null);
        _strategyMappingRepoMock
            .Setup(repository => repository.GetByConnectionAndExternalIdAsync(connection.Id, platformTrade.StrategyExternalId))
            .ReturnsAsync((StrategyMapping?)null);
        _strategyRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync(new List<StrategyDefinition>());
        _strategyRepoMock.Setup(repository => repository.AddAsync(It.IsAny<StrategyDefinition>()))
            .Returns(Task.CompletedTask);
        _strategyRepoMock.Setup(repository => repository.SaveChangesAsync()).ReturnsAsync(1);
        _strategyMappingRepoMock.Setup(repository => repository.AddAsync(It.IsAny<StrategyMapping>()))
            .Returns(Task.CompletedTask);
        _tradeRepoMock.Setup(repository => repository.AddAsync(It.IsAny<ImportedTrade>()))
            .Returns(Task.CompletedTask);
        _unitOfWorkMock.Setup(unitOfWork => unitOfWork.SaveChangesAsync()).ReturnsAsync(1);

        await _sut.ImportFromChangeAsync(connection.Id, filePath);

        _tradeRepoMock.Verify(repository => repository.AddAsync(
            It.Is<ImportedTrade>(trade =>
                trade.ExternalId == platformTrade.ExternalId
                && trade.Symbol == platformTrade.Symbol
                && trade.ConnectionId == connection.Id)), Times.Once);
        _strategyMappingRepoMock.Verify(
            repository => repository.AddAsync(It.IsAny<StrategyMapping>()), Times.Once);
        _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task ImportFromChangeAsync_PortfolioFile_Should_UpdatePortfolioAndSyncOpenPositions()
    {
        var connection = CreateConnection();
        const string filePath = @"C:\MT4\Data\portfolio_status.json";
        Portfolio NewPortfolio(string name) => new(Guid.NewGuid(), name, 0, 0, new Money(1_000m, Currency.USD));

        var unlinked = NewPortfolio("Unlinked portfolio");
        var otherConnection = NewPortfolio("Portfolio on another connection");
        otherConnection.SetPlatformReference(CreateConnection().Id, "portfolio-1");
        var otherExternalId = NewPortfolio("Another portfolio on the same connection");
        otherExternalId.SetPlatformReference(connection.Id, "portfolio-2");
        var portfolio = NewPortfolio("Existing portfolio");
        portfolio.SetPlatformReference(connection.Id, "portfolio-1");
        var changedTrade = new ImportedTrade { ExternalId = "101", Profit = 2m };
        var unchangedTrade = new ImportedTrade { ExternalId = "102", Profit = 3m };
        var strategyId = Guid.NewGuid();
        var strategy = new PlatformStrategy
        {
            ExternalId = "EA-1",
            OpenPositions =
            [
                new OpenPosition { Ticket = 101, Symbol = "EURUSD", Type = "Buy", Profit = 5m },
                new OpenPosition { Ticket = 102, Symbol = "GBPUSD", Type = "Sell", Profit = 3m },
                new OpenPosition { Ticket = 103, Symbol = "USDJPY", Type = "Buy", Profit = 7m }
            ]
        };
        var snapshot = new PlatformPortfolio
        {
            ExternalId = "portfolio-1",
            Name = "Updated portfolio",
            Balance = 20_000m,
            Strategies = [strategy]
        };
        var plugin = new Mock<IPlatformPlugin>();
        var parser = new Mock<IPlatformDataParser>();

        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _pluginLoaderMock.Setup(loader => loader.GetPlugin(connection.PlatformId))
            .Returns(plugin.Object);
        plugin.Setup(value => value.GetParsers()).Returns([parser.Object]);
        parser.Setup(value => value.ParsePortfolio("portfolio data")).Returns(snapshot);
        _fileImportServiceMock.Setup(service => service.ReadFileAsync(filePath))
            .ReturnsAsync("portfolio data");
        _portfolioRepoMock.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync([unlinked, otherConnection, otherExternalId, portfolio]);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("101"))
            .ReturnsAsync(changedTrade);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("102"))
            .ReturnsAsync(unchangedTrade);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("103"))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(repository => repository.AddAsync(It.IsAny<ImportedTrade>()))
            .Returns(Task.CompletedTask);
        _strategyMappingRepoMock.Setup(repository =>
                repository.GetByConnectionAndExternalIdAsync(connection.Id, "EA-1"))
            .ReturnsAsync(new StrategyMapping(Guid.NewGuid(), connection.Id, "EA-1", strategyId));
        _unitOfWorkMock.Setup(unitOfWork => unitOfWork.SaveChangesAsync()).ReturnsAsync(1);

        await _sut.ImportFromChangeAsync(connection.Id, filePath);

        portfolio.AllocatedCapital.Amount.Should().Be(20_000m);
        portfolio.LastSyncedAt.Should().NotBeNull();
        _portfolioRepoMock.Verify(repository => repository.Update(portfolio), Times.Once);
        _portfolioRepoMock.Verify(repository => repository.Update(It.Is<Portfolio>(p => p.Id != portfolio.Id)), Times.Never);
        _portfolioRepoMock.Verify(repository => repository.AddAsync(It.IsAny<Portfolio>()), Times.Never);
        changedTrade.Profit.Should().Be(5m);
        _tradeRepoMock.Verify(repository => repository.Update(changedTrade), Times.Once);
        _tradeRepoMock.Verify(repository => repository.Update(unchangedTrade), Times.Never);
        _tradeRepoMock.Verify(repository => repository.AddAsync(
            It.Is<ImportedTrade>(trade =>
                trade.ExternalId == "103"
                && trade.StrategyId == strategyId
                && trade.ConnectionId == connection.Id)), Times.Once);
        _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(), Times.Exactly(2));
    }

    [Fact]
    public async Task ImportFromChangeAsync_TradesFile_Should_DeduplicateAndUpdateExistingTrades()
    {
        var connection = CreateConnection();
        const string filePath = @"C:\MT4\Data\trades.json";
        var openedAt = DateTime.UtcNow.AddHours(-1);
        var closedAt = openedAt.AddMinutes(5);
        var openVersion = new PlatformTrade
        {
            ExternalId = "new-ticket",
            StrategyExternalId = "EA-1",
            Symbol = "EURUSD",
            OpenTime = openedAt
        };
        var closedVersion = openVersion with
        {
            ClosePrice = 1.12m,
            CloseTime = closedAt,
            Profit = 25m
        };
        var existingTrade = new ImportedTrade
        {
            ExternalId = "existing-ticket",
            StrategyId = Guid.Empty,
            CloseTime = null
        };
        var alreadyClosedTrade = new ImportedTrade
        {
            ExternalId = "already-closed",
            StrategyId = Guid.NewGuid(),
            CloseTime = closedAt
        };
        var platformTradeToClose = new PlatformTrade
        {
            ExternalId = "existing-ticket",
            StrategyExternalId = "EA-1",
            ClosePrice = 1.15m,
            CloseTime = closedAt,
            Profit = 30m,
            Commission = -1m,
            Swap = 2m
        };
        var platformTradeAlreadyClosed = new PlatformTrade
        {
            ExternalId = "already-closed",
            StrategyExternalId = "EA-1",
            ClosePrice = 1.2m,
            CloseTime = closedAt.AddMinutes(1)
        };
        var plugin = new Mock<IPlatformPlugin>();
        var parser = new Mock<IPlatformDataParser>();
        var strategyId = Guid.NewGuid();

        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _pluginLoaderMock.Setup(loader => loader.GetPlugin(connection.PlatformId))
            .Returns(plugin.Object);
        plugin.Setup(value => value.GetParsers()).Returns([parser.Object]);
        parser.Setup(value => value.ParseTrades("trade data"))
            .Returns([openVersion, closedVersion, platformTradeToClose, platformTradeAlreadyClosed]);
        _fileImportServiceMock.Setup(service => service.ReadFileAsync(filePath))
            .ReturnsAsync("trade data");
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("new-ticket"))
            .ReturnsAsync((ImportedTrade?)null);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("existing-ticket"))
            .ReturnsAsync(existingTrade);
        _tradeRepoMock.Setup(repository => repository.GetByExternalIdAsync("already-closed"))
            .ReturnsAsync(alreadyClosedTrade);
        _tradeRepoMock.Setup(repository => repository.AddAsync(It.IsAny<ImportedTrade>()))
            .Returns(Task.CompletedTask);
        _strategyMappingRepoMock.Setup(repository =>
                repository.GetByConnectionAndExternalIdAsync(connection.Id, "EA-1"))
            .ReturnsAsync(new StrategyMapping(Guid.NewGuid(), connection.Id, "EA-1", strategyId));
        _unitOfWorkMock.Setup(unitOfWork => unitOfWork.SaveChangesAsync()).ReturnsAsync(1);

        await _sut.ImportFromChangeAsync(connection.Id, filePath);

        _tradeRepoMock.Verify(repository => repository.AddAsync(
            It.Is<ImportedTrade>(trade =>
                trade.ExternalId == "new-ticket"
                && trade.CloseTime == closedAt
                && trade.ClosePrice == 1.12m)), Times.Once);
        existingTrade.StrategyId.Should().Be(strategyId);
        existingTrade.ClosePrice.Should().Be(1.15m);
        existingTrade.CloseTime.Should().Be(closedAt);
        existingTrade.Profit.Should().Be(30m);
        existingTrade.Commission.Should().Be(-1m);
        existingTrade.Swap.Should().Be(2m);
        alreadyClosedTrade.ClosePrice.Should().BeNull();
        _tradeRepoMock.Verify(repository => repository.Update(existingTrade), Times.Exactly(2));
        _tradeRepoMock.Verify(repository => repository.Update(alreadyClosedTrade), Times.Never);
        _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task ImportFromChangeAsync_Should_SkipWhenPluginParserOrContentIsUnavailable()
    {
        var connection = CreateConnection();
        const string filePath = @"C:\MT4\Data\portfolio_status.json";
        var plugin = new Mock<IPlatformPlugin>();
        var parser = new Mock<IPlatformDataParser>();

        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _pluginLoaderMock.SetupSequence(loader => loader.GetPlugin(connection.PlatformId))
            .Returns((IPlatformPlugin?)null)
            .Returns(plugin.Object)
            .Returns(plugin.Object)
            .Returns(plugin.Object);
        plugin.SetupSequence(value => value.GetParsers())
            .Returns(Array.Empty<IPlatformDataParser>())
            .Returns([parser.Object])
            .Returns([parser.Object]);
        _fileImportServiceMock.SetupSequence(service => service.ReadFileAsync(filePath))
            .ReturnsAsync((string?)null)
            .ReturnsAsync(string.Empty);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await _sut.ImportFromChangeAsync(connection.Id, filePath);
        }

        _fileImportServiceMock.Verify(service => service.ReadFileAsync(filePath), Times.Exactly(2));
        parser.Verify(value => value.ParsePortfolio(It.IsAny<string>()), Times.Never);
        _portfolioRepoMock.Verify(repository => repository.AddAsync(It.IsAny<Portfolio>()), Times.Never);
    }

    [Fact]
    public async Task ImportFromChangeAsync_Should_ContainParserFailures()
    {
        var connection = CreateConnection();
        const string filePath = @"C:\MT4\Data\portfolio_status.json";
        var plugin = new Mock<IPlatformPlugin>();
        var parser = new Mock<IPlatformDataParser>();
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connection.Id))
            .ReturnsAsync(connection);
        _pluginLoaderMock.Setup(loader => loader.GetPlugin(connection.PlatformId))
            .Returns(plugin.Object);
        plugin.Setup(value => value.GetParsers()).Returns([parser.Object]);
        _fileImportServiceMock.Setup(service => service.ReadFileAsync(filePath))
            .ReturnsAsync("invalid portfolio");
        parser.Setup(value => value.ParsePortfolio("invalid portfolio"))
            .Throws<FormatException>();

        var act = () => _sut.ImportFromChangeAsync(connection.Id, filePath);

        await act.Should().NotThrowAsync();
        _portfolioRepoMock.Verify(repository => repository.AddAsync(It.IsAny<Portfolio>()), Times.Never);
    }

    [Fact]
    public async Task ImportFromChangeAsync_UnknownConnection_Should_ReturnWithoutReadingFile()
    {
        var connectionId = Guid.NewGuid();
        _connectionRepoMock.Setup(repository => repository.GetByIdAsync(connectionId))
            .ReturnsAsync((PlatformConnection?)null);

        await _sut.ImportFromChangeAsync(connectionId, "portfolio_status.json");

        _fileImportServiceMock.Verify(service => service.ReadFileAsync(It.IsAny<string>()), Times.Never);
    }

    private static PlatformConnection CreateConnection()
    {
        var config = new PlatformConfig
        {
            PlatformType = PlatformType.MetaTrader4,
            DataFormat = DataFormat.Json,
            FilePath = @"C:\MT4\Data\portfolio.json"
        };

        return PlatformConnection.Create("metatrader4", "MetaTrader 4", config);
    }

    private PlatformService CreateService(IConnectionStatusStore statusStore) =>
        new(
            _pluginLoaderMock.Object,
            _connectionRepoMock.Object,
            _dataRepoMock.Object,
            _portfolioRepoMock.Object,
            _tradeRepoMock.Object,
            _fileImportServiceMock.Object,
            statusStore,
            _eventDispatcherMock.Object,
            _scopeFactoryMock.Object,
            _unitOfWorkMock.Object,
            _strategyMappingRepoMock.Object,
            _strategyRepoMock.Object);
}
