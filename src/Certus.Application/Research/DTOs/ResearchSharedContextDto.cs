namespace Certus.Application.Research.DTOs;

public sealed record ResearchSharedContextDto(
    Guid ReferenceId,
    string DisplayName,
    string StorageKey,
    string MediaType,
    long SizeBytes,
    string ContentHash,
    string Content,
    string? OriginalUrl);
