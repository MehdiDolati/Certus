using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Discovery;

public class MarkerMetadataTests
{
    [Fact]
    public void Format_ValidImmutableId_Should_UseExactMarkerForm()
    {
        StableIdentityMarker.Format("E1.2")
            .Should().Be("<!-- certus-backlog-id: E1.2 -->");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void Format_EmptyOrWhitespaceId_Should_Throw(string immutableId)
    {
        var act = () => StableIdentityMarker.Format(immutableId);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Format_IdContainingClosingDelimiter_Should_Throw()
    {
        var act = () => StableIdentityMarker.Format("E1.2 --> extension");

        act.Should().Throw<ArgumentException>()
            .WithParameterName("immutableId");
    }

    [Theory]
    [InlineData("E1.2")]
    [InlineData("Feature ID: alpha/beta")]
    public void FormatAndTryParse_ValidId_Should_RoundTrip(string immutableId)
    {
        var marker = StableIdentityMarker.Format(immutableId);
        var parsed = StableIdentityMarker.TryParse(marker, out var ids);

        parsed.Should().BeTrue();
        ids.Should().Equal(immutableId);
    }

    [Fact]
    public void TryParse_ExactMarker_Should_ReturnItsId()
    {
        var parsed = StableIdentityMarker.TryParse(
            "Manual content\n<!-- certus-backlog-id: E1.2 -->\nMore content",
            out var ids);

        parsed.Should().BeTrue();
        ids.Should().Equal("E1.2");
    }

    [Fact]
    public void TryParse_MultipleIds_Should_ReturnEachDistinctIdInEncounterOrder()
    {
        var parsed = StableIdentityMarker.TryParse(
            "<!-- certus-backlog-id: E1.2 -->\n<!-- certus-backlog-id: F1.1 -->",
            out var ids);

        parsed.Should().BeTrue();
        ids.Should().Equal("E1.2", "F1.1");
    }

    [Fact]
    public void TryParse_DuplicateMarker_Should_ReturnOneDistinctId()
    {
        var parsed = StableIdentityMarker.TryParse(
            "<!-- certus-backlog-id: E1.2 -->\n<!-- certus-backlog-id: E1.2 -->",
            out var ids);

        parsed.Should().BeTrue();
        ids.Should().Equal("E1.2");
    }

    [Fact]
    public void TryParse_EmptyOrMalformedMarker_Should_NotReturnAnId()
    {
        var parsed = StableIdentityMarker.TryParse(
            "<!-- certus-backlog-id:  -->\n" +
            "<!-- certus-backlog-id:E1.2 -->\n" +
            "<!-- certus-backlog-id: E1.2-->",
            out var ids);

        parsed.Should().BeFalse();
        ids.Should().BeEmpty();
    }

    [Fact]
    public void TryParse_EmptyBody_Should_ReturnFalseAndNoIds()
    {
        var parsed = StableIdentityMarker.TryParse(string.Empty, out var ids);

        parsed.Should().BeFalse();
        ids.Should().BeEmpty();
    }

    [Fact]
    public void DiscoverExactMarkers_NoMatchingIssue_Should_ReturnNoIssues()
    {
        var issues = new[]
        {
            Issue("A different title", "No stable marker here."),
            Issue("E1.2", "Title similarity is not identity.")
        };

        BacklogDiscovery.DiscoverExactMarkers(issues, "E1.2")
            .Should().BeEmpty();
    }

    [Fact]
    public void DiscoverExactMarkers_OneExactMarker_Should_ReturnThatIssue()
    {
        var matchingIssue = Issue(
            "An unrelated title",
            $"Manual description{Environment.NewLine}{StableIdentityMarker.Format("E1.2")}");
        var issues = new[]
        {
            Issue("E1.2", "Title-only match."),
            matchingIssue
        };

        BacklogDiscovery.DiscoverExactMarkers(issues, "E1.2")
            .Should().ContainSingle()
            .Which.Should().BeSameAs(matchingIssue);
    }

    [Fact]
    public void DiscoverExactMarkers_MultipleMatchingIssues_Should_ReturnEveryMatchForConflictHandling()
    {
        var firstMatch = Issue("First", StableIdentityMarker.Format("E1.2"));
        var secondMatch = Issue("Second", StableIdentityMarker.Format("E1.2"));
        var issues = new[]
        {
            firstMatch,
            Issue("E1.2", "A title match is not an identity match."),
            secondMatch
        };

        BacklogDiscovery.DiscoverExactMarkers(issues, "E1.2")
            .Should().Equal(firstMatch, secondMatch);
    }

    [Fact]
    public void Parse_CompleteMetadataBlock_Should_ReadEveryOperationState()
    {
        var result = ImporterMetadata.TryParse(MetadataBlock(
            issueCreated: "completed",
            issueType: "failed",
            nativePriority: "conflict",
            projectMembership: "pending",
            projectStatus: "completed",
            parentRelationship: "failed"));

        result.IsValid.Should().BeTrue();
        result.Metadata.Should().NotBeNull();
        result.Metadata!.IssueCreated.Should().Be(OperationState.Completed);
        result.Metadata.IssueType.Should().Be(OperationState.Failed);
        result.Metadata.NativePriority.Should().Be(OperationState.Conflict);
        result.Metadata.ProjectMembership.Should().Be(OperationState.Pending);
        result.Metadata.ProjectStatus.Should().Be(OperationState.Completed);
        result.Metadata.ParentRelationship.Should().Be(OperationState.Failed);
    }

    [Theory]
    [InlineData("pending", OperationState.Pending)]
    [InlineData("completed", OperationState.Completed)]
    [InlineData("failed", OperationState.Failed)]
    [InlineData("conflict", OperationState.Conflict)]
    public void Parse_AllowedState_Should_AcceptState(string stateText, OperationState expectedState)
    {
        var result = ImporterMetadata.TryParse(MetadataBlock(issueType: stateText));

        result.IsValid.Should().BeTrue();
        result.Metadata!.IssueType.Should().Be(expectedState);
    }

    [Fact]
    public void Parse_MissingMetadataBlock_Should_RejectAsConflict()
    {
        var result = ImporterMetadata.TryParse("Existing issue body without importer metadata.");

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parse_MissingOneDelimiter_Should_RejectAsConflict(bool omitStartDelimiter)
    {
        var block = MetadataBlock();
        var malformedBlock = omitStartDelimiter
            ? block[(ImporterMetadata.StartDelimiter.Length + Environment.NewLine.Length)..]
            : block[..^($"{Environment.NewLine}{ImporterMetadata.EndDelimiter}".Length)];

        var result = ImporterMetadata.TryParse(malformedBlock);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_DuplicateBlocks_Should_RejectAsConflict()
    {
        var body = $"{MetadataBlock()}{Environment.NewLine}{MetadataBlock()}";

        var result = ImporterMetadata.TryParse(body);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_DuplicateKeys_Should_RejectAsConflict()
    {
        var block = MetadataBlock()
            .Replace(
                ImporterMetadata.EndDelimiter,
                $"issue_type: completed{Environment.NewLine}{ImporterMetadata.EndDelimiter}");

        var result = ImporterMetadata.TryParse(block);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_UnknownKey_Should_RejectAsConflict()
    {
        var block = MetadataBlock()
            .Replace(
                ImporterMetadata.EndDelimiter,
                $"unexpected_operation: pending{Environment.NewLine}{ImporterMetadata.EndDelimiter}");

        var result = ImporterMetadata.TryParse(block);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_InvalidState_Should_RejectAsConflict()
    {
        var block = MetadataBlock(issueType: "in_progress");

        var result = ImporterMetadata.TryParse(block);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_IncompleteMetadataBlock_Should_RejectAsConflict()
    {
        var block = MetadataBlock()
            .Replace(
                $"parent_relationship: pending{Environment.NewLine}",
                string.Empty);

        var result = ImporterMetadata.TryParse(block);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_MalformedMetadataLine_Should_RejectAsConflict()
    {
        var block = MetadataBlock()
            .Replace(
                ImporterMetadata.EndDelimiter,
                $"not-a-key-value{Environment.NewLine}{ImporterMetadata.EndDelimiter}");

        var result = ImporterMetadata.TryParse(block);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Parse_ReversedDelimiters_Should_RejectAsConflict()
    {
        var body = $"{ImporterMetadata.EndDelimiter}{Environment.NewLine}" +
                   $"{MetadataBlock()}{Environment.NewLine}" +
                   $"{ImporterMetadata.StartDelimiter}";

        var result = ImporterMetadata.TryParse(body);

        result.IsValid.Should().BeFalse();
        result.Metadata.Should().BeNull();
    }

    [Fact]
    public void Update_ExistingBlock_Should_PreserveManualContentAndReplaceOnlyThatBlock()
    {
        var manualPrefix = $"Manual introduction{Environment.NewLine}{Environment.NewLine}";
        var manualSuffix = $"{Environment.NewLine}{Environment.NewLine}Manual footer";
        var body = $"{manualPrefix}{MetadataBlock()}{manualSuffix}";
        var newMetadata = new ImporterOperationMetadata
        {
            IssueType = OperationState.Completed
        };
        var replacementBlock = ImporterMetadata.Update(string.Empty, newMetadata);

        var updated = ImporterMetadata.Update(body, newMetadata);

        updated.Should().Be($"{manualPrefix}{replacementBlock}{manualSuffix}");
    }

    [Fact]
    public void AppendMetadata_MissingBlock_Should_CreateDelimiters()
    {
        var body = "Manual body";

        var updated = ImporterMetadata.Update(body, new ImporterOperationMetadata());

        updated.Should().Contain(ImporterMetadata.StartDelimiter);
        updated.Should().Contain(ImporterMetadata.EndDelimiter);
        updated.Should().Contain("Manual body");
    }

    private static GitHubIssue Issue(string title, string? body) =>
        new() { Title = title, Body = body };

    private static string MetadataBlock(
        string issueCreated = "pending",
        string issueType = "pending",
        string nativePriority = "pending",
        string projectMembership = "pending",
        string projectStatus = "pending",
        string parentRelationship = "pending") =>
        string.Join(Environment.NewLine,
            ImporterMetadata.StartDelimiter,
            $"issue_created: {issueCreated}",
            $"issue_type: {issueType}",
            $"native_priority: {nativePriority}",
            $"project_membership: {projectMembership}",
            $"project_status: {projectStatus}",
            $"parent_relationship: {parentRelationship}",
            ImporterMetadata.EndDelimiter);
}
