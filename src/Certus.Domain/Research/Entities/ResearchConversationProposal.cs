using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;

namespace Certus.Domain.Research.Entities;

public sealed class ResearchConversationProposal
{
    public Guid ProposalId { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid MessageId { get; private set; }
    public QuestionObservationContent Payload { get; private set; } = null!;
    public FormulationReadiness Readiness { get; private set; }
    public string? BlockingClarification { get; private set; }
    public ProposalReviewStatus ReviewStatus { get; private set; }
    public Guid? ApprovedArtifactId { get; private set; }

    private ResearchConversationProposal() { }

    public ResearchConversationProposal(
        QuestionObservationContent payload,
        FormulationReadiness readiness,
        string? blockingClarification = null)
    {
        ProposalId = Guid.NewGuid();
        Payload = payload ?? throw new ArgumentNullException(nameof(payload));
        ReviewStatus = ProposalReviewStatus.Pending;
        SetReadiness(readiness, blockingClarification);
    }

    internal void AttachTo(Guid conversationId, Guid messageId)
    {
        if (conversationId == Guid.Empty || messageId == Guid.Empty)
        {
            throw new ArgumentException("A proposal must be attached to a persisted conversation message.");
        }

        ConversationId = conversationId;
        MessageId = messageId;
    }

    public void UpdateAfterClarification(
        QuestionObservationContent payload,
        FormulationReadiness readiness,
        string? blockingClarification)
    {
        if (ReviewStatus != ProposalReviewStatus.Pending
            || Readiness != FormulationReadiness.NeedsClarification)
        {
            throw new InvalidOperationException("Only a pending clarification proposal can be updated.");
        }

        Payload = payload ?? throw new ArgumentNullException(nameof(payload));
        SetReadiness(readiness, blockingClarification);
    }

    public void Approve(Guid artifactId)
    {
        if (ReviewStatus != ProposalReviewStatus.Pending)
        {
            throw new InvalidOperationException("Only pending proposals can be approved.");
        }

        if (Readiness != FormulationReadiness.ReadyForReview)
        {
            throw new InvalidOperationException("A proposal must pass the quality gate before approval.");
        }

        if (artifactId == Guid.Empty)
        {
            throw new ArgumentException("An approved artifact must have an identity.", nameof(artifactId));
        }

        ApprovedArtifactId = artifactId;
        ReviewStatus = ProposalReviewStatus.Approved;
    }

    public void Reject()
    {
        if (ReviewStatus != ProposalReviewStatus.Pending)
        {
            throw new InvalidOperationException("Only pending proposals can be rejected.");
        }

        ReviewStatus = ProposalReviewStatus.Rejected;
    }

    private void SetReadiness(FormulationReadiness readiness, string? blockingClarification)
    {
        if (!Enum.IsDefined(readiness))
        {
            throw new ArgumentOutOfRangeException(nameof(readiness));
        }

        if (readiness == FormulationReadiness.NeedsClarification
            && string.IsNullOrWhiteSpace(blockingClarification))
        {
            throw new ArgumentException(
                "A blocking clarification is required for a provisional proposal.",
                nameof(blockingClarification));
        }

        if (readiness == FormulationReadiness.ReadyForReview
            && !string.IsNullOrWhiteSpace(blockingClarification))
        {
            throw new ArgumentException(
                "A review-ready proposal cannot retain a blocking clarification.",
                nameof(blockingClarification));
        }

        Readiness = readiness;
        BlockingClarification = blockingClarification;
    }
}
