using Certus.Domain.Platform.Interfaces;
using Certus.Infrastructure.Platform;
using FluentAssertions;

namespace Certus.Infrastructure.Tests;

public class FileImportServiceTests : IDisposable
{
    private readonly FileImportService _sut;
    private readonly string _testDirectory;

    public FileImportServiceTests()
    {
        _sut = new FileImportService();
        _testDirectory = Path.Combine(Path.GetTempPath(), $"certus_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDirectory);
    }

    // AC-015: Given a file that doesn't exist, when reading, then null is returned
    [Fact]
    public async Task ReadFileAsync_Should_Return_Null_When_File_Not_Found()
    {
        var result = await _sut.ReadFileAsync(Path.Combine(_testDirectory, "nonexistent.json"));
        result.Should().BeNull();
    }

    [Fact]
    public async Task ReadFileAsync_Should_Return_ExistingContent()
    {
        const string content = "{\"test\": \"data\"}";
        var filePath = Path.Combine(_testDirectory, "existing.json");
        await File.WriteAllTextAsync(filePath, content);

        var result = await _sut.ReadFileAsync(filePath);

        result.Should().Be(content);
    }

    // AC-014: Given a locked file, when reading, then the service retries up to 3 times with backoff
    [Fact]
    public async Task ReadFileAsync_Should_Retry_When_File_Locked()
    {
        var filePath = Path.Combine(_testDirectory, "locked.json");
        File.WriteAllText(filePath, "{\"test\": \"data\"}");

        // Lock the file
        using var lockStream = File.Open(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        // Read should retry and eventually fail (return null) since file is locked
        var result = await _sut.ReadFileAsync(filePath);

        // File is still locked, so result should be null after retries
        result.Should().BeNull();

        lockStream.Close();
    }

    // AC-016: Given a FileSystemWatcher watching a file, when the file changes, then a FileChanged event is raised
    [Fact]
    public void FileSystemWatcher_Should_Raise_Event_On_Change()
    {
        var connectionId = Guid.NewGuid();
        var filePath = Path.Combine(_testDirectory, "portfolio.json");
        File.WriteAllText(filePath, "{\"initial\": true}");

        using var eventReceived = new ManualResetEventSlim(false);
        FileImportEventArgs? receivedArgs = null;

        _sut.FileChanged += (sender, args) =>
        {
            receivedArgs = args;
            eventReceived.Set();
        };

        _sut.StartWatching(connectionId, filePath);

        // Wait for watcher to be ready
        Thread.Sleep(200);

        // Modify the file
        File.WriteAllText(filePath, "{\"updated\": true}");

        // Wait for event with a generous timeout for CI
        var raised = eventReceived.Wait(TimeSpan.FromSeconds(5));

        raised.Should().BeTrue("the FileSystemWatcher should fire a Changed event within the timeout");
        receivedArgs.Should().NotBeNull();
        receivedArgs!.ConnectionId.Should().Be(connectionId);
    }

    [Fact]
    public void IsWatching_Should_Return_True_After_Start()
    {
        var connectionId = Guid.NewGuid();
        var filePath = Path.Combine(_testDirectory, "test.json");
        File.WriteAllText(filePath, "{}");

        _sut.StartWatching(connectionId, filePath);

        _sut.IsWatching(connectionId).Should().BeTrue();
    }

    [Fact]
    public void IsWatching_Should_Return_False_After_Stop()
    {
        var connectionId = Guid.NewGuid();
        var filePath = Path.Combine(_testDirectory, "test.json");
        File.WriteAllText(filePath, "{}");

        _sut.StartWatching(connectionId, filePath);
        _sut.StopWatching(connectionId);

        _sut.IsWatching(connectionId).Should().BeFalse();
    }

    [Fact]
    public async Task StartWatchingDirectory_Should_IgnoreFilesOutsideConfiguredPatterns()
    {
        var connectionId = Guid.NewGuid();
        using var eventReceived = new ManualResetEventSlim(false);
        FileImportEventArgs? receivedArgs = null;
        _sut.FileChanged += (_, args) =>
        {
            receivedArgs = args;
            eventReceived.Set();
        };

        _sut.StartWatchingDirectory(connectionId, _testDirectory, [".csv"]);
        await Task.Delay(100);
        await File.WriteAllTextAsync(Path.Combine(_testDirectory, "ignored.txt"), "not selected");
        eventReceived.Wait(TimeSpan.FromMilliseconds(300)).Should().BeFalse();
        await File.WriteAllTextAsync(Path.Combine(_testDirectory, "selected.csv"), "selected content");

        eventReceived.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
        receivedArgs.Should().NotBeNull();
        receivedArgs!.ConnectionId.Should().Be(connectionId);
        receivedArgs.FilePath.Should().EndWith("selected.csv");
        receivedArgs.Content.Should().Be("selected content");
    }

    [Fact]
    public void GetLastModifiedTime_Should_ReturnFileTimestampOnlyWhenFileIsWatched()
    {
        var connectionId = Guid.NewGuid();
        var filePath = Path.Combine(_testDirectory, "timestamp.json");
        File.WriteAllText(filePath, "{}");

        _sut.GetLastModifiedTime(connectionId).Should().BeNull();
        _sut.StartWatching(connectionId, filePath);

        _sut.GetLastModifiedTime(connectionId)
            .Should().Be(File.GetLastWriteTimeUtc(filePath));
    }

    [Fact]
    public void StartWatching_Should_ThrowAfterServiceIsDisposed()
    {
        _sut.Dispose();

        var act = () => _sut.StartWatching(Guid.NewGuid(), Path.Combine(_testDirectory, "late.json"));

        act.Should().Throw<ObjectDisposedException>();
    }

    public void Dispose()
    {
        _sut.Dispose();
        if (Directory.Exists(_testDirectory))
        {
            try { Directory.Delete(_testDirectory, true); }
            catch { /* cleanup best effort */ }
        }
    }
}
