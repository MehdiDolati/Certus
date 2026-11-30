using System.Security.Cryptography;

namespace Certus.Infrastructure.Research;

public sealed class LocalResearchContentStore
{
    private readonly string _rootPath;

    public LocalResearchContentStore(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        _rootPath = Path.GetFullPath(rootPath);
    }

    public void EnsureAvailable()
    {
        if (File.Exists(_rootPath))
        {
            throw new IOException("The configured research shared-content storage root is a file, not a directory.");
        }

        try
        {
            Directory.CreateDirectory(_rootPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException("The configured research shared-content storage root is unavailable.", exception);
        }
    }

    public async Task<(string StorageKey, string ContentHash)> StoreAsync(
        byte[] content,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        EnsureAvailable();

        var storageKey = Guid.NewGuid().ToString("N");
        var path = GetPath(storageKey);
        try
        {
            await File.WriteAllBytesAsync(path, content, cancellationToken);
        }
        catch
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            throw;
        }

        return (storageKey, Convert.ToHexString(SHA256.HashData(content)));
    }

    public async Task<byte[]> ReadAsync(
        string storageKey,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        EnsureAvailable();
        var path = GetPath(storageKey);
        await using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (source.Length > maxBytes)
        {
            throw new InvalidOperationException("The stored shared-context content exceeds its permitted size.");
        }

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
                throw new InvalidOperationException("The stored shared-context content exceeds its permitted size.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
    }

    public void Delete(string storageKey)
    {
        EnsureAvailable();
        var path = GetPath(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string GetPath(string storageKey)
    {
        if (storageKey.Length != 32 || !Guid.TryParseExact(storageKey, "N", out _))
        {
            throw new InvalidOperationException("The shared-content storage key is invalid.");
        }

        return Path.Combine(_rootPath, storageKey);
    }
}
