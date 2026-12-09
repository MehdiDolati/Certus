using System.Collections.Concurrent;
using Certus.Application.Platform;
using Certus.Application.Platform.DTOs;
using Certus.Domain.Platform.Aggregates;
using Certus.Domain.Platform.Enums;
using Certus.Domain.Platform.Interfaces;
using Certus.Domain.Platform.Repositories;
using Certus.Domain.Platform.ValueObjects;
using Certus.Infrastructure.Platform;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Certus.Infrastructure.Tests;

public class ConnectionWatcherServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        $"certus-connection-watcher-{Guid.NewGuid():N}");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_Startup_Should_ContinueRestoringWatchersAndImportingFiles(bool injectFailures)
    {
        var directoryPath = Path.Combine(_root, "directory-connection");
        Directory.CreateDirectory(directoryPath);
        var portfolioPath = Path.Combine(directoryPath, "portfolio_status.json");
        var tradesPath = Path.Combine(directoryPath, "trades.json");
        await File.WriteAllTextAsync(portfolioPath, "{}");
        await File.WriteAllTextAsync(tradesPath, "{}");

        var fileConnectionDirectory = Path.Combine(_root, "file-connection");
        Directory.CreateDirectory(fileConnectionDirectory);
        var singleFilePath = Path.Combine(fileConnectionDirectory, "portfolio.json");
        await File.WriteAllTextAsync(singleFilePath, "{}");

        var directoryConnection = CreateConnection(directoryPath, useFileWatcher: true);
        var fileConnection = CreateConnection(singleFilePath, useFileWatcher: true);
        var disabledConnection = CreateConnection(
            Path.Combine(_root, "disabled"),
            useFileWatcher: false);
        var failedConnection = injectFailures ? CreateConnection(singleFilePath, useFileWatcher: true) : null;
        var connections = new List<PlatformConnection> { directoryConnection, fileConnection, disabledConnection };
        if (failedConnection is not null)
            connections.Insert(0, failedConnection);
        var importsCompleted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var repository = new FakePlatformConnectionRepository(connections);
        var platformService = new RecordingPlatformService(importsCompleted, injectFailures ? portfolioPath : null);
        var fileImportService = new RecordingFileImportService(failedConnection?.Id);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IPlatformConnectionRepository>(repository);
        services.AddScoped<IPlatformService>(_ => platformService);
        using var provider = services.BuildServiceProvider();
        using var watcher = new ConnectionWatcherService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            fileImportService,
            NullLogger<ConnectionWatcherService>.Instance);

        await watcher.StartAsync(CancellationToken.None);
        await importsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await watcher.StopAsync(CancellationToken.None);

        fileImportService.DirectoryWatchRequests.Should().Contain(
            (directoryConnection.Id, directoryPath, "portfolio_status.json"));
        fileImportService.DirectoryWatchRequests.Should().Contain(
            (fileConnection.Id, fileConnectionDirectory, "portfolio_status.json"));
        fileImportService.FileWatchRequests.Should().Contain(
            (directoryConnection.Id, tradesPath));
        fileImportService.FileWatchRequests.Should().Contain(
            (fileConnection.Id, Path.Combine(fileConnectionDirectory, "trades.json")));
        platformService.Imports.Should().BeEquivalentTo(
        new[]
        {
            (directoryConnection.Id, portfolioPath),
            (directoryConnection.Id, tradesPath),
            (fileConnection.Id, singleFilePath)
        });
        platformService.Imports.Should().NotContain(item => item.ConnectionId == disabledConnection.Id);
        if (failedConnection is not null)
        {
            fileImportService.DirectoryWatchRequests.Should().Contain(
                (failedConnection.Id, fileConnectionDirectory, "portfolio_status.json"));
            fileImportService.FileWatchRequests.Should().NotContain(item => item.ConnectionId == failedConnection.Id);
        }
    }

    [Fact]
    public async Task FileChanged_MatchingConnection_Should_ContinueImportingAfterFailure()
    {
        var connection = CreateConnection(Path.Combine(_root, "initial.json"), useFileWatcher: true);
        var failingPath = Path.Combine(_root, "failed.json");
        var changedPath = Path.Combine(_root, "changed.json");
        var repository = new FakePlatformConnectionRepository([connection]);
        var platformService = new RecordingPlatformService(importsCompleted: null, failingPath: failingPath);
        using var fileImportService = new RecordingFileImportService(failingConnectionId: null);
        using var provider = new ServiceCollection()
            .AddSingleton<IPlatformConnectionRepository>(repository)
            .AddScoped<IPlatformService>(_ => platformService)
            .BuildServiceProvider();
        using var watcher = new ConnectionWatcherService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            fileImportService,
            NullLogger<ConnectionWatcherService>.Instance);

        await watcher.StartAsync(CancellationToken.None);
        await watcher.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));

        // Fake imports return completed tasks, so these events are handled inline.
        fileImportService.RaiseFileChanged(Guid.NewGuid(), changedPath);
        fileImportService.RaiseFileChanged(connection.Id, failingPath);
        fileImportService.RaiseFileChanged(connection.Id, changedPath);

        platformService.Imports.Should().Equal(
            (connection.Id, failingPath),
            (connection.Id, changedPath));
    }

    [Fact]
    public async Task ExecuteAsync_RepositoryFailure_Should_LogStartupError()
    {
        var failure = new IOException("Could not list platform connections in test.");
        var repository = new FakePlatformConnectionRepository([], failure);
        var logger = new RecordingLogger();
        using var fileImportService = new RecordingFileImportService(failingConnectionId: null);
        using var provider = new ServiceCollection()
            .AddSingleton<IPlatformConnectionRepository>(repository)
            .BuildServiceProvider();
        using var watcher = new ConnectionWatcherService(
            provider.GetRequiredService<IServiceScopeFactory>(), fileImportService, logger);

        await watcher.StartAsync(CancellationToken.None);
        await watcher.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));

        logger.Entries.Should().Equal((LogLevel.Error, "Failed to restore file watchers on startup", failure));
        fileImportService.DirectoryWatchRequests.Should().BeEmpty();
        fileImportService.FileWatchRequests.Should().BeEmpty();
    }

    private static PlatformConnection CreateConnection(string filePath, bool useFileWatcher) =>
        PlatformConnection.Create(
            "metatrader4",
            "MetaTrader 4",
            new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = filePath,
                UseFileWatcher = useFileWatcher
            });

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class FakePlatformConnectionRepository(
        IReadOnlyList<PlatformConnection> connections,
        Exception? getAllFailure = null) : IPlatformConnectionRepository
    {
        public Task<PlatformConnection?> GetByIdAsync(Guid id) =>
            Task.FromResult(connections.FirstOrDefault(connection => connection.Id == id));

        public Task<IReadOnlyList<PlatformConnection>> GetAllAsync() =>
            getAllFailure is null
                ? Task.FromResult(connections)
                : Task.FromException<IReadOnlyList<PlatformConnection>>(getAllFailure);

        public Task<IReadOnlyList<PlatformConnection>> GetByPlatformAsync(string platformId) =>
            Task.FromResult<IReadOnlyList<PlatformConnection>>(
                connections.Where(connection => connection.PlatformId == platformId).ToList());

        public Task<IReadOnlyList<PlatformConnection>> GetByPlatformAndPathAsync(
            string platformId,
            string filePath) =>
            Task.FromResult<IReadOnlyList<PlatformConnection>>(
                connections.Where(connection =>
                    connection.PlatformId == platformId
                    && connection.Config.FilePath == filePath).ToList());

        public Task AddAsync(PlatformConnection connection) => Task.CompletedTask;

        public void Update(PlatformConnection connection) { }
    }

    private sealed class RecordingLogger : ILogger<ConnectionWatcherService>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }

    private sealed class RecordingPlatformService(
        TaskCompletionSource<bool>? importsCompleted,
        string? failingPath) : IPlatformService
    {
        private readonly ConcurrentQueue<(Guid ConnectionId, string FilePath)> _imports = new();

        public IReadOnlyCollection<(Guid ConnectionId, string FilePath)> Imports => _imports.ToArray();

        public Task ImportFromChangeAsync(Guid connectionId, string filePath)
        {
            _imports.Enqueue((connectionId, filePath));
            if (importsCompleted is not null && _imports.Count == 3)
            {
                importsCompleted.TrySetResult(true);
            }

            return filePath == failingPath
                ? Task.FromException(new IOException("Import failed in test."))
                : Task.CompletedTask;
        }

        public Task<PlatformConnectionDto> ConnectAsync(ConnectPlatformRequest request) =>
            Unsupported<PlatformConnectionDto>();

        public Task DisconnectAsync(Guid connectionId) => Unsupported();

        public Task<List<PlatformConnectionDto>> GetConnectionsAsync() =>
            Unsupported<List<PlatformConnectionDto>>();

        public Task<PlatformConnectionDto?> GetConnectionAsync(Guid connectionId) =>
            Unsupported<PlatformConnectionDto?>();

        public Task<PlatformStatusDto> GetStatusAsync(Guid connectionId) =>
            Unsupported<PlatformStatusDto>();

        public Task<PlatformPortfolioDto?> ImportPortfolioAsync(
            Guid connectionId,
            string externalPortfolioId,
            string? portfolioName = null) =>
            Unsupported<PlatformPortfolioDto?>();

        public Task<List<PlatformStrategyDto>> GetStrategiesAsync(Guid connectionId, string portfolioExternalId) =>
            Unsupported<List<PlatformStrategyDto>>();

        public Task<ImportTradesResult> ImportTradesAsync(
            Guid connectionId,
            string strategyExternalId,
            DateTime? from = null,
            DateTime? to = null) =>
            Unsupported<ImportTradesResult>();

        public Task<PlatformDashboardDto> GetDashboardAsync() =>
            Unsupported<PlatformDashboardDto>();

        private static Task<T> Unsupported<T>() =>
            Task.FromException<T>(new NotSupportedException());

        private static Task Unsupported() =>
            Task.FromException(new NotSupportedException());
    }

    private sealed class RecordingFileImportService(Guid? failingConnectionId) : IFileImportService
    {
        private EventHandler<FileImportEventArgs>? _fileChanged;

        public event EventHandler<FileImportEventArgs>? FileChanged
        {
            add => _fileChanged += value;
            remove => _fileChanged -= value;
        }

        public void RaiseFileChanged(Guid connectionId, string filePath) =>
            _fileChanged?.Invoke(this, new FileImportEventArgs
            {
                ConnectionId = connectionId,
                FilePath = filePath
            });

        public List<(Guid ConnectionId, string Directory, string Pattern)> DirectoryWatchRequests { get; } = [];
        public List<(Guid ConnectionId, string FilePath)> FileWatchRequests { get; } = [];

        public void StartWatching(Guid connectionId, string filePath) =>
            FileWatchRequests.Add((connectionId, filePath));

        public void StartWatchingFile(Guid connectionId, string filePath, string watcherKey) =>
            FileWatchRequests.Add((connectionId, filePath));

        public void StartWatchingDirectory(Guid connectionId, string directory, string[] filePatterns)
        {
            DirectoryWatchRequests.Add((connectionId, directory, filePatterns[0]));
            if (connectionId == failingConnectionId)
                throw new IOException("Watcher setup failed in test.");
        }

        public void StopWatching(Guid connectionId) { }

        public bool IsWatching(Guid connectionId) => false;

        public DateTime? GetLastModifiedTime(Guid connectionId) => null;

        public Task<string?> ReadFileAsync(string filePath) => Task.FromResult<string?>(null);

        public void Dispose() => _fileChanged = null;
    }
}
