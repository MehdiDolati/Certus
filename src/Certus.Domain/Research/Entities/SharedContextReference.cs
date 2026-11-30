using Certus.Domain.Research.Enums;
using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Entities;

public sealed class SharedContextReference : Entity
{
    public Guid ConversationId { get; private set; }
    public SharedContextKind Kind { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public string? OriginalUrl { get; private set; }
    public string? StorageKey { get; private set; }
    public string MediaType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string ContentHash { get; private set; } = string.Empty;
    public ContentExtractionStatus ExtractionStatus { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private SharedContextReference() { }

    public SharedContextReference(
        SharedContextKind kind,
        string displayName,
        string? originalUrl,
        string? storageKey,
        string mediaType,
        long sizeBytes,
        string contentHash,
        ContentExtractionStatus extractionStatus)
        : base(Guid.NewGuid())
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (!Enum.IsDefined(extractionStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(extractionStatus));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentHash);
        if (sizeBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes));
        }

        if (kind == SharedContextKind.UserProvidedUrl && string.IsNullOrWhiteSpace(originalUrl))
        {
            throw new ArgumentException("A user-provided URL must retain its original address.", nameof(originalUrl));
        }

        if (extractionStatus == ContentExtractionStatus.Ready && string.IsNullOrWhiteSpace(storageKey))
        {
            throw new ArgumentException("Ready content must have an opaque storage key.", nameof(storageKey));
        }

        Kind = kind;
        DisplayName = displayName;
        OriginalUrl = originalUrl;
        StorageKey = storageKey;
        MediaType = mediaType;
        SizeBytes = sizeBytes;
        ContentHash = contentHash;
        ExtractionStatus = extractionStatus;
        CreatedAt = DateTime.UtcNow;
    }

    internal void AttachTo(Guid conversationId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException("A shared-context reference must belong to a conversation.", nameof(conversationId));
        }

        if (ConversationId != Guid.Empty && ConversationId != conversationId)
        {
            throw new InvalidOperationException("A shared-context reference cannot be moved between conversations.");
        }

        ConversationId = conversationId;
    }
}
