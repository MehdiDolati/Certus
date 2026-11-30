using System.Security.Cryptography;
using System.Text;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Ports;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;

namespace Certus.Infrastructure.Research;

public sealed class ResearchSharedContextProcessor : IResearchSharedContextProcessor
{
    private const int MaxFileBytes = 5 * 1024 * 1024;
    private const int MaxUrlBytes = 2 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly LocalResearchContentStore _contentStore;
    private readonly ResearchUrlFetcher? _urlFetcher;

    public ResearchSharedContextProcessor(
        LocalResearchContentStore contentStore,
        ResearchUrlFetcher? urlFetcher = null)
    {
        _contentStore = contentStore;
        _urlFetcher = urlFetcher;
    }

    public async Task<ResearchSharedContextDto> ProcessFileAsync(
        string fileName,
        Stream content,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(content);
        _contentStore.EnsureAvailable();

        var extension = Path.GetExtension(fileName);
        var mediaType = extension.Equals(".md", StringComparison.OrdinalIgnoreCase)
            ? "text/markdown"
            : extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)
                ? "text/plain"
                : throw new InvalidOperationException("Only UTF-8 plain-text and Markdown files are supported.");

        var bytes = await ReadBoundedAsync(content, MaxFileBytes, cancellationToken);
        var text = DecodeUtf8(bytes);
        var stored = await _contentStore.StoreAsync(bytes, cancellationToken);
        return new ResearchSharedContextDto(
            Guid.NewGuid(),
            Path.GetFileName(fileName),
            stored.StorageKey,
            mediaType,
            bytes.Length,
            stored.ContentHash,
            text,
            null);
    }

    public async Task<ResearchSharedContextDto> ProcessUrlAsync(
        Uri url,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        _contentStore.EnsureAvailable();
        var fetched = await (_urlFetcher
            ?? throw new InvalidOperationException("URL-based shared-content processing is unavailable."))
            .FetchAsync(url, cancellationToken);
        var bytes = StrictUtf8.GetBytes(fetched.Content);
        if (bytes.Length > MaxUrlBytes)
        {
            throw new InvalidOperationException("The fetched URL content exceeds the 2 MiB limit.");
        }

        var stored = await _contentStore.StoreAsync(bytes, cancellationToken);
        return new ResearchSharedContextDto(
            Guid.NewGuid(),
            url.ToString(),
            stored.StorageKey,
            fetched.MediaType,
            bytes.Length,
            stored.ContentHash,
            fetched.Content,
            url.ToString());
    }

    public async Task<ResearchSharedContextDto> LoadAsync(
        SharedContextReference reference,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var maxBytes = reference.Kind == SharedContextKind.UploadedTextFile ? MaxFileBytes : MaxUrlBytes;
        var bytes = await _contentStore.ReadAsync(
            reference.StorageKey
                ?? throw new InvalidOperationException("The shared-context reference has no storage key."),
            maxBytes,
            cancellationToken);
        var content = DecodeUtf8(bytes);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        if (bytes.LongLength != reference.SizeBytes
            || !string.Equals(hash, reference.ContentHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The stored shared-context content failed integrity validation.");
        }

        return new ResearchSharedContextDto(
            reference.Id,
            reference.DisplayName,
            reference.StorageKey,
            reference.MediaType,
            reference.SizeBytes,
            reference.ContentHash,
            content,
            reference.OriginalUrl);
    }

    public Task DeleteAsync(
        ResearchSharedContextDto context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _contentStore.Delete(context.StorageKey);
        return Task.CompletedTask;
    }

    private static async Task<byte[]> ReadBoundedAsync(
        Stream source,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                return buffer.ToArray();
            }

            if (buffer.Length + read > maxBytes)
            {
                throw new InvalidOperationException($"Shared content exceeds the {maxBytes / (1024 * 1024)} MiB limit.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
    }

    private static string DecodeUtf8(byte[] bytes)
    {
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidOperationException("Shared content must be valid UTF-8 text.", exception);
        }
    }
}
