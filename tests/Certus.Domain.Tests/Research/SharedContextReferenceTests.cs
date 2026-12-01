using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using FluentAssertions;

namespace Certus.Domain.Tests.Research;

public class SharedContextReferenceTests
{
    [Fact]
    public void SharedContextReference_UploadedFile_Should_PreserveMetadataAndAttachToConversation()
    {
        var reference = new SharedContextReference(
            SharedContextKind.UploadedTextFile,
            "research-notes.md",
            null,
            "opaque-storage-key",
            "text/markdown",
            25,
            "content-hash",
            ContentExtractionStatus.Ready);
        var conversation = new ResearchConversation();

        conversation.AddSharedContextReference(reference);

        reference.Id.Should().NotBeEmpty();
        reference.ConversationId.Should().Be(conversation.Id);
        reference.Kind.Should().Be(SharedContextKind.UploadedTextFile);
        reference.DisplayName.Should().Be("research-notes.md");
        reference.OriginalUrl.Should().BeNull();
        reference.StorageKey.Should().Be("opaque-storage-key");
        reference.MediaType.Should().Be("text/markdown");
        reference.SizeBytes.Should().Be(25);
        reference.ContentHash.Should().Be("content-hash");
        reference.ExtractionStatus.Should().Be(ContentExtractionStatus.Ready);
        reference.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void SharedContextReference_UserProvidedUrl_Should_RetainExactUrl()
    {
        const string url = "https://research.example/source?q=EUR%2FUSD";

        var reference = new SharedContextReference(
            SharedContextKind.UserProvidedUrl,
            url,
            url,
            "opaque-storage-key",
            "text/html",
            64,
            "content-hash",
            ContentExtractionStatus.Ready);

        reference.Kind.Should().Be(SharedContextKind.UserProvidedUrl);
        reference.DisplayName.Should().Be(url);
        reference.OriginalUrl.Should().Be(url);
    }

    [Fact]
    public void SharedContextReference_InvalidMetadata_Should_RejectConstruction()
    {
        var invalidKind = () => Create((SharedContextKind)int.MaxValue);
        var invalidExtractionStatus = () => Create(
            SharedContextKind.UploadedTextFile,
            (ContentExtractionStatus)int.MaxValue);
        var blankDisplayName = () => new SharedContextReference(
            SharedContextKind.UploadedTextFile, " ", null, "key", "text/plain", 0, "hash", ContentExtractionStatus.Ready);
        var blankMediaType = () => new SharedContextReference(
            SharedContextKind.UploadedTextFile, "notes.txt", null, "key", " ", 0, "hash", ContentExtractionStatus.Ready);
        var blankHash = () => new SharedContextReference(
            SharedContextKind.UploadedTextFile, "notes.txt", null, "key", "text/plain", 0, " ", ContentExtractionStatus.Ready);
        var negativeSize = () => new SharedContextReference(
            SharedContextKind.UploadedTextFile, "notes.txt", null, "key", "text/plain", -1, "hash", ContentExtractionStatus.Ready);
        var urlWithoutOriginalAddress = () => new SharedContextReference(
            SharedContextKind.UserProvidedUrl, "source", null, "key", "text/plain", 0, "hash", ContentExtractionStatus.Ready);
        var readyWithoutStorageKey = () => new SharedContextReference(
            SharedContextKind.UploadedTextFile, "notes.txt", null, null, "text/plain", 0, "hash", ContentExtractionStatus.Ready);

        invalidKind.Should().Throw<ArgumentOutOfRangeException>();
        invalidExtractionStatus.Should().Throw<ArgumentOutOfRangeException>();
        blankDisplayName.Should().Throw<ArgumentException>();
        blankMediaType.Should().Throw<ArgumentException>();
        blankHash.Should().Throw<ArgumentException>();
        negativeSize.Should().Throw<ArgumentOutOfRangeException>();
        urlWithoutOriginalAddress.Should().Throw<ArgumentException>();
        readyWithoutStorageKey.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SharedContextReference_AttachedToAnotherConversation_Should_RejectReassignment()
    {
        var reference = Create();
        var firstConversation = new ResearchConversation();
        firstConversation.AddSharedContextReference(reference);

        var addToSecondConversation = () =>
            new ResearchConversation().AddSharedContextReference(reference);

        addToSecondConversation.Should().Throw<InvalidOperationException>();
    }

    private static SharedContextReference Create(
        SharedContextKind kind = SharedContextKind.UploadedTextFile,
        ContentExtractionStatus extractionStatus = ContentExtractionStatus.Ready) =>
        new(
            kind,
            kind == SharedContextKind.UserProvidedUrl ? "https://research.example/" : "notes.txt",
            kind == SharedContextKind.UserProvidedUrl ? "https://research.example/" : null,
            extractionStatus == ContentExtractionStatus.Ready ? "opaque-key" : null,
            "text/plain",
            0,
            "hash",
            extractionStatus);
}
