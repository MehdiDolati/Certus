using System.Net;
using System.Text;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Infrastructure.Research;
using FluentAssertions;

namespace Certus.Infrastructure.Tests.Research;

public class ResearchSharedContextStorageTests
{
    [Fact]
    public async Task ResearchSharedContextProcessor_TextFile_Should_StoreExactContentWithOpaqueKey()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        const string text = "  Notes about EUR/USD\nچرا؟  ";
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));

        var result = await processor.ProcessFileAsync(
            "research-notes.md",
            new MemoryStream(Encoding.UTF8.GetBytes(text)),
            CancellationToken.None);

        result.Content.Should().Be(text);
        result.SizeBytes.Should().Be(Encoding.UTF8.GetByteCount(text));
        Path.GetFileName(result.StorageKey).Should().NotBe("research-notes.md");
        File.ReadAllText(Path.Combine(root, result.StorageKey)).Should().Be(text);
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_UnsupportedFile_Should_RejectWithoutStoring()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));

        var act = () => processor.ProcessFileAsync(
            "research-notes.exe",
            new MemoryStream([1, 2, 3]),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        Directory.GetFiles(root).Should().BeEmpty();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_StorageRootOccupiedByFile_Should_FailBeforeAcceptingContent()
    {
        var root = CreateTemporaryPath();
        File.WriteAllText(root, "not a directory");
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));

        var act = () => processor.ProcessFileAsync(
            "notes.md",
            new MemoryStream(Encoding.UTF8.GetBytes("notes")),
            CancellationToken.None);

        await act.Should().ThrowAsync<IOException>()
            .WithMessage("*storage*");
        File.Delete(root);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_InvalidUtf8_Should_RejectWithoutStoring()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));

        var act = () => processor.ProcessFileAsync(
            "notes.txt",
            new MemoryStream([0xC3, 0x28]),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*valid UTF-8*");
        Directory.GetFiles(root).Should().BeEmpty();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_FileOverFiveMiB_Should_RejectWithoutTruncation()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));
        var content = new MemoryStream(new byte[5 * 1024 * 1024 + 1]);

        var act = () => processor.ProcessFileAsync("notes.md", content, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*5 MiB*");
        Directory.GetFiles(root).Should().BeEmpty();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_Load_Should_VerifyStoredContentHash()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        const string text = "Selected context";
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));
        var stored = await processor.ProcessFileAsync(
            "notes.txt",
            new MemoryStream(Encoding.UTF8.GetBytes(text)),
            CancellationToken.None);
        var reference = new SharedContextReference(
            SharedContextKind.UploadedTextFile,
            stored.DisplayName,
            null,
            stored.StorageKey,
            stored.MediaType,
            stored.SizeBytes,
            stored.ContentHash,
            ContentExtractionStatus.Ready);

        var loaded = await processor.LoadAsync(reference, CancellationToken.None);

        loaded.Content.Should().Be(text);
        await File.WriteAllTextAsync(Path.Combine(root, stored.StorageKey), "Changed content");
        var act = () => processor.LoadAsync(reference, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*integrity*");
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task LoadAsync_ContentOverUrlByteLimit_Should_AllowFileReferenceButRejectUrlReference()
    {
        const int urlLimitBytes = 2 * 1024 * 1024;
        var text = new string('a', urlLimitBytes - 1) + "é";
        var bytes = Encoding.UTF8.GetBytes(text);
        var root = CreateTemporaryPath();
        var store = new LocalResearchContentStore(root);
        var processor = new ResearchSharedContextProcessor(store);

        try
        {
            var stored = await store.StoreAsync(bytes, CancellationToken.None);
            SharedContextReference CreateReference(SharedContextKind kind, string? originalUrl) =>
                new(kind, "notes.txt", originalUrl, stored.StorageKey, "text/plain", bytes.Length,
                    stored.ContentHash, ContentExtractionStatus.Ready);
            var urlReference = CreateReference(SharedContextKind.UserProvidedUrl, "https://research.example/notes.txt");
            var fileReference = CreateReference(SharedContextKind.UploadedTextFile, null);

            var loadUrl = () => processor.LoadAsync(urlReference, CancellationToken.None);
            await loadUrl.Should().ThrowAsync<InvalidOperationException>().WithMessage("*permitted size*");

            var loaded = await processor.LoadAsync(fileReference, CancellationToken.None);
            loaded.Content.Should().Be(text);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task LocalResearchContentStore_StoreReadAndDelete_Should_UseOpaqueKeyAndEnforceReadLimit()
    {
        var root = CreateTemporaryPath();
        var store = new LocalResearchContentStore(root);
        var content = Encoding.UTF8.GetBytes("Selected research notes.");

        var stored = await store.StoreAsync(content, CancellationToken.None);

        stored.StorageKey.Should().MatchRegex("^[0-9a-f]{32}$");
        stored.ContentHash.Should().Be(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)));
        (await store.ReadAsync(stored.StorageKey, content.Length, CancellationToken.None)).Should().Equal(content);
        var oversizedRead = () => store.ReadAsync(stored.StorageKey, content.Length - 1, CancellationToken.None);
        await oversizedRead.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*permitted size*");

        store.Delete(stored.StorageKey);
        File.Exists(Path.Combine(root, stored.StorageKey)).Should().BeFalse();
        store.Delete(stored.StorageKey);
        var invalidKey = () => store.Delete("..\\outside");
        invalidKey.Should().Throw<InvalidOperationException>()
            .WithMessage("*storage key is invalid*");
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task LocalResearchContentStore_StoreCanceled_Should_NotLeavePartialContent()
    {
        var root = CreateTemporaryPath();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var store = new LocalResearchContentStore(root);

        var act = () => store.StoreAsync(Encoding.UTF8.GetBytes("Selected notes."), cancellationSource.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        Directory.GetFiles(root).Should().BeEmpty();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void LocalResearchContentStore_UnavailableParent_Should_FailWithStorageContext()
    {
        var parentFile = CreateTemporaryPath();
        File.WriteAllText(parentFile, "not a directory");
        var store = new LocalResearchContentStore(Path.Combine(parentFile, "child"));

        var act = () => store.EnsureAvailable();

        act.Should().Throw<IOException>()
            .WithMessage("*storage root is unavailable*");
        File.Delete(parentFile);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_ProcessUrl_Should_StoreFetchedTextAndProvenance()
    {
        var root = CreateTemporaryPath();
        var url = new Uri("https://research.example/notes");
        const string content = "Selected linked research notes.";
        var fetcher = new ResearchUrlFetcher(
            new FixedAddressResolver(),
            new FixedUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "text/html")
            }));
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root), fetcher);

        var result = await processor.ProcessUrlAsync(url, CancellationToken.None);

        result.OriginalUrl.Should().Be(url.ToString());
        result.DisplayName.Should().Be(url.ToString());
        result.Content.Should().Be(content);
        result.MediaType.Should().Be("text/html");
        result.SizeBytes.Should().Be(Encoding.UTF8.GetByteCount(content));
        File.ReadAllText(Path.Combine(root, result.StorageKey)).Should().Be(content);
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_UrlWithoutFetcher_Should_FailExplicitly()
    {
        var root = CreateTemporaryPath();
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));

        var act = () => processor.ProcessUrlAsync(
            new Uri("https://research.example/notes"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*processing is unavailable*");
        Directory.Exists(root).Should().BeTrue();
        Directory.GetFiles(root).Should().BeEmpty();
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_LoadWithoutStorageKey_Should_FailClearly()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));
        var reference = new SharedContextReference(
            SharedContextKind.UploadedTextFile,
            "notes.md",
            null,
            null,
            "text/markdown",
            0,
            "hash",
            ContentExtractionStatus.Failed);

        var act = () => processor.LoadAsync(reference, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*no storage key*");
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task ResearchSharedContextProcessor_Delete_Should_HonorCancellationAndRemoveStoredContent()
    {
        var root = CreateTemporaryPath();
        Directory.CreateDirectory(root);
        var processor = new ResearchSharedContextProcessor(new LocalResearchContentStore(root));
        var stored = await processor.ProcessFileAsync(
            "notes.txt",
            new MemoryStream(Encoding.UTF8.GetBytes("Selected notes.")),
            CancellationToken.None);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        var canceledDelete = () => processor.DeleteAsync(stored, cancellationSource.Token);
        await canceledDelete.Should().ThrowAsync<OperationCanceledException>();
        File.Exists(Path.Combine(root, stored.StorageKey)).Should().BeTrue();

        await processor.DeleteAsync(stored, CancellationToken.None);

        File.Exists(Path.Combine(root, stored.StorageKey)).Should().BeFalse();
        Directory.Delete(root, recursive: true);
    }

    private static string CreateTemporaryPath() =>
        Path.Combine(Path.GetTempPath(), $"certus-research-context-{Guid.NewGuid():N}");

    private sealed class FixedAddressResolver : IResearchAddressResolver
    {
        public Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Parse("93.184.216.34")]);
    }

    private sealed class FixedUrlTransport(HttpResponseMessage response) : IResearchUrlTransport
    {
        public Task<HttpResponseMessage> SendAsync(
            Uri uri,
            IPAddress vettedAddress,
            CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }
}
