using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;
using FluentAssertions;

namespace Certus.Domain.Tests.Research;

public class ResearchConversationProposalTests
{
    [Fact]
    public void ResearchConversationProposal_AttachToAgentMessage_Should_RetainProposalIdentityAndOwnership()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An initial idea");
        var proposal = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);

        var message = conversation.AddAgentMessage("A reviewable draft.", [proposal]);

        proposal.ProposalId.Should().NotBeEmpty();
        proposal.ConversationId.Should().Be(conversation.Id);
        proposal.MessageId.Should().Be(message.Id);
        proposal.Payload.RawInput.Should().Be("An initial idea");
        proposal.Readiness.Should().Be(FormulationReadiness.ReadyForReview);
        proposal.BlockingClarification.Should().BeNull();
        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Pending);
        proposal.ApprovedArtifactId.Should().BeNull();
        message.ConversationId.Should().Be(conversation.Id);
        message.Sequence.Should().Be(2);
        message.Role.Should().Be(ResearchConversationMessageRole.Agent);
        message.Content.Should().Be("A reviewable draft.");
        message.Proposals.Should().ContainSingle().Which.Should().BeSameAs(proposal);
    }

    [Fact]
    public void ResearchConversationProposal_AnswerBlockingClarification_Should_UpdatePendingProposal()
    {
        var proposal = new ResearchConversationProposal(
            Content(),
            FormulationReadiness.NeedsClarification,
            "Which session should be compared?");
        var revisedContent = Content();

        proposal.UpdateAfterClarification(
            revisedContent,
            FormulationReadiness.ReadyForReview,
            blockingClarification: null);

        proposal.Payload.Should().BeSameAs(revisedContent);
        proposal.Readiness.Should().Be(FormulationReadiness.ReadyForReview);
        proposal.BlockingClarification.Should().BeNull();
        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Pending);
    }

    [Fact]
    public void ResearchConversationProposal_ApproveReadyProposal_Should_RecordArtifactAndPreventFurtherReview()
    {
        var proposal = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);
        var artifactId = Guid.NewGuid();

        proposal.Approve(artifactId);

        proposal.ApprovedArtifactId.Should().Be(artifactId);
        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Approved);
        var approveAgain = () => proposal.Approve(Guid.NewGuid());
        var rejectAfterApproval = () => proposal.Reject();
        approveAgain.Should().Throw<InvalidOperationException>();
        rejectAfterApproval.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ResearchConversationProposal_RejectPendingProposal_Should_NotCreateArtifact()
    {
        var proposal = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);

        proposal.Reject();

        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Rejected);
        proposal.ApprovedArtifactId.Should().BeNull();
        var rejectAgain = () => proposal.Reject();
        rejectAgain.Should().Throw<InvalidOperationException>();
        var approveRejected = () => proposal.Approve(Guid.NewGuid());
        approveRejected.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ResearchConversationProposal_InvalidReadinessAndReviewTransitions_Should_Reject()
    {
        var nullPayload = () => new ResearchConversationProposal(
            null!,
            FormulationReadiness.ReadyForReview);
        var invalidReadiness = () => new ResearchConversationProposal(
            Content(),
            (FormulationReadiness)int.MaxValue);
        var missingBlocker = () => new ResearchConversationProposal(
            Content(),
            FormulationReadiness.NeedsClarification);
        var blockerOnReadyProposal = () => new ResearchConversationProposal(
            Content(),
            FormulationReadiness.ReadyForReview,
            "Unneeded blocker");
        var blockedProposal = new ResearchConversationProposal(
            Content(),
            FormulationReadiness.NeedsClarification,
            "Which session?");
        var updateWithNullPayload = () => blockedProposal.UpdateAfterClarification(
            null!,
            FormulationReadiness.ReadyForReview,
            null);
        var updateWithBlockerOnReady = () => blockedProposal.UpdateAfterClarification(
            Content(),
            FormulationReadiness.ReadyForReview,
            "Which session?");
        var updateToClarificationWithoutBlocker = () => blockedProposal.UpdateAfterClarification(
            Content(),
            FormulationReadiness.NeedsClarification,
            " ");
        var approveBlocked = () => blockedProposal.Approve(Guid.NewGuid());
        var approveWithoutIdentity = () =>
        {
            var ready = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);
            ready.Approve(Guid.Empty);
        };

        nullPayload.Should().Throw<ArgumentNullException>().WithParameterName("payload");
        invalidReadiness.Should().Throw<ArgumentOutOfRangeException>();
        missingBlocker.Should().Throw<ArgumentException>();
        blockerOnReadyProposal.Should().Throw<ArgumentException>();
        updateWithNullPayload.Should().Throw<ArgumentNullException>();
        updateWithBlockerOnReady.Should().Throw<ArgumentException>();
        updateToClarificationWithoutBlocker.Should().Throw<ArgumentException>();
        approveBlocked.Should().Throw<InvalidOperationException>();
        approveWithoutIdentity.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ResearchConversationProposal_UpdatedOrReviewedProposal_Should_RejectFurtherClarification()
    {
        var ready = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);
        var updateReady = () => ready.UpdateAfterClarification(
            Content(),
            FormulationReadiness.ReadyForReview,
            null);
        var rejected = new ResearchConversationProposal(Content(), FormulationReadiness.NeedsClarification, "Which session?");
        rejected.Reject();
        var updateRejected = () => rejected.UpdateAfterClarification(
            Content(),
            FormulationReadiness.ReadyForReview,
            null);

        updateReady.Should().Throw<InvalidOperationException>();
        updateRejected.Should().Throw<InvalidOperationException>();
    }

    private static QuestionObservationContent Content() =>
        new(
            "An initial idea",
            "A core observation",
            "Researcher-provided context",
            [],
            "An interpretation",
            "An unknown",
            "How does the observation vary?",
            [],
            "Compare defined sessions",
            "Which sessions should be compared?");
}
