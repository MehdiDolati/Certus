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
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void QuestionObservationArtifact_EmptyStorageLocation_Should_RejectApproval(string? storageLocation)
    {
        var act = () => QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            storageLocation!,
            Content(),
            DateTime.UtcNow);

        act.Should().Throw<ArgumentException>().WithParameterName(nameof(storageLocation));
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

    [Fact]
    public void QuestionObservationArtifact_MissingSourceIdentityOrNonUtcApprovalTime_Should_RejectApproval()
    {
        var conversationId = Guid.NewGuid();
        var proposalId = Guid.NewGuid();
        var content = Content();
        var missingConversation = () => QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            Guid.Empty,
            proposalId,
            null,
            "Research backlog",
            content,
            DateTime.UtcNow);
        var missingProposal = () => QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            conversationId,
            Guid.Empty,
            null,
            "Research backlog",
            content,
            DateTime.UtcNow);
        var nonUtcApproval = () => QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            conversationId,
            proposalId,
            null,
            "Research backlog",
            content,
            DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Local));

        missingConversation.Should().Throw<ArgumentException>()
            .WithParameterName("sourceConversationId");
        missingProposal.Should().Throw<ArgumentException>()
            .WithParameterName("proposalId");
        nonUtcApproval.Should().Throw<ArgumentException>()
            .WithParameterName("approvedAt");
    }

    [Fact]
    public void QuestionObservationArtifact_InvalidEvidenceAndRelatedQuestions_Should_RejectApproval()
    {
        var invalidProvenance = WithEvidence(
            Content(),
            new Certus.Domain.Research.ValueObjects.QuestionObservationEvidence(
                "A claim",
                (EvidenceProvenance)int.MaxValue,
                null));
        var traceableEvidenceWithoutSource = WithEvidence(
            Content(),
            new Certus.Domain.Research.ValueObjects.QuestionObservationEvidence(
                "A claim",
                EvidenceProvenance.Traceable,
                null));
        var blankRelatedQuestion = WithRelatedQuestion(Content(), " ");

        var invalidProvenanceApproval = () => Approve(invalidProvenance);
        var missingEvidenceSourceApproval = () => Approve(traceableEvidenceWithoutSource);
        var blankRelatedQuestionApproval = () => Approve(blankRelatedQuestion);

        invalidProvenanceApproval.Should().Throw<ArgumentOutOfRangeException>();
        missingEvidenceSourceApproval.Should().Throw<ArgumentException>()
            .WithParameterName("sourceReference");
        blankRelatedQuestionApproval.Should().Throw<ArgumentException>()
            .WithParameterName("questionText");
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

    private static QuestionObservationArtifact Approve(QuestionObservationContent content) =>
        QuestionObservationArtifact.CreateApproved(
            "Volatility observation",
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            "Research backlog",
            content,
            DateTime.UtcNow);

    private static QuestionObservationContent WithEvidence(
        QuestionObservationContent content,
        Certus.Domain.Research.ValueObjects.QuestionObservationEvidence evidence) =>
        new(
            content.RawInput,
            content.CoreObservationQuestion,
            content.Context,
            [evidence],
            content.AssumptionsInterpretations,
            content.Unknowns,
            content.PrimaryResearchQuestion,
            content.RelatedQuestions,
            content.Scope,
            content.OpenClarifications);

    private static QuestionObservationContent WithRelatedQuestion(
        QuestionObservationContent content,
        string question) =>
        new(
            content.RawInput,
            content.CoreObservationQuestion,
            content.Context,
            content.EvidenceItems,
            content.AssumptionsInterpretations,
            content.Unknowns,
            content.PrimaryResearchQuestion,
            [question],
            content.Scope,
            content.OpenClarifications);
}
