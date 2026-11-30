using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;
using FluentAssertions;

namespace Certus.Domain.Tests.Research;

public class QuestionObservationArtifactTests
{
    [Fact]
    public void QuestionObservationArtifact_ApprovedProposal_Should_MapContentAndRelationships()
    {
        var content = Content();
        var conversationId = Guid.NewGuid();
        var proposalId = Guid.NewGuid();
        var sourceQuestionId = Guid.NewGuid();
        var approvedAt = DateTime.UtcNow;

        var artifact = QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            conversationId,
            proposalId,
            sourceQuestionId,
            " Research backlog ",
            content,
            approvedAt);

        artifact.ArtifactName.Should().Be("Volatility observation");
        artifact.SourceConversationId.Should().Be(conversationId);
        artifact.ProposalId.Should().Be(proposalId);
        artifact.SourceQuestionId.Should().Be(sourceQuestionId);
        artifact.StorageLocation.Should().Be("Research backlog");
        artifact.ApprovedAt.Should().Be(approvedAt);
        artifact.RawInput.Should().Be(content.RawInput);
        artifact.EvidenceItems.Should().ContainSingle()
            .Which.Claim.Should().Be("The researcher observed a wider range.");
        artifact.RelatedQuestions.Should().ContainSingle()
            .Which.QuestionText.Should().Be("Does this differ by session?");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void QuestionObservationArtifact_EmptyStorageLocation_Should_RejectApproval(string storageLocation)
    {
        var act = () => QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            storageLocation,
            Content(),
            DateTime.UtcNow);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void QuestionObservationArtifact_OverlengthStorageLocation_Should_RejectApproval()
    {
        var act = () => QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            new string('x', 201),
            Content(),
            DateTime.UtcNow);

        act.Should().Throw<ArgumentException>();
    }

    private static QuestionObservationContent Content() =>
        new(
            "  Does the range widen?\n  ",
            "The observed range may widen.",
            "Researcher-provided chart observation.",
            [
                new QuestionObservationEvidence(
                    "The researcher observed a wider range.",
                    EvidenceProvenance.UserReported,
                    null)
            ],
            "The difference may be session-related.",
            "The relevant session is not yet known.",
            "How does the observed range vary by session?",
            ["Does this differ by session?"],
            "Compare the specified sessions.",
            "Which sessions should be compared?");
}
