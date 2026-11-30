using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;
using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Aggregates;

public sealed class QuestionObservationArtifact : AggregateRoot
{
    private readonly List<FormulationEvidence> _evidenceItems = [];
    private readonly List<RelatedResearchQuestion> _relatedQuestions = [];

    public string ArtifactName { get; private set; } = string.Empty;
    public Guid SourceConversationId { get; private set; }
    public Guid ProposalId { get; private set; }
    public Guid? SourceQuestionId { get; private set; }
    public string StorageLocation { get; private set; } = string.Empty;
    public DateTime ApprovedAt { get; private set; }
    public string RawInput { get; private set; } = string.Empty;
    public string CoreObservationQuestion { get; private set; } = string.Empty;
    public string Context { get; private set; } = string.Empty;
    public IReadOnlyCollection<FormulationEvidence> EvidenceItems => _evidenceItems.AsReadOnly();
    public string AssumptionsInterpretations { get; private set; } = string.Empty;
    public string Unknowns { get; private set; } = string.Empty;
    public string PrimaryResearchQuestion { get; private set; } = string.Empty;
    public IReadOnlyCollection<RelatedResearchQuestion> RelatedQuestions => _relatedQuestions.AsReadOnly();
    public string Scope { get; private set; } = string.Empty;
    public string OpenClarifications { get; private set; } = string.Empty;

    private QuestionObservationArtifact()
        : base(Guid.NewGuid())
    {
    }

    public static QuestionObservationArtifact CreateApproved(
        string artifactName,
        Guid sourceConversationId,
        Guid proposalId,
        Guid? sourceQuestionId,
        string storageLocation,
        QuestionObservationContent content,
        DateTime approvedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactName);
        if (sourceConversationId == Guid.Empty)
        {
            throw new ArgumentException("A source conversation is required.", nameof(sourceConversationId));
        }

        if (proposalId == Guid.Empty)
        {
            throw new ArgumentException("A proposal identity is required.", nameof(proposalId));
        }

        ArgumentNullException.ThrowIfNull(content);
        if (approvedAt.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Approval time must be UTC.", nameof(approvedAt));
        }

        var trimmedLocation = storageLocation?.Trim();
        if (string.IsNullOrEmpty(trimmedLocation) || trimmedLocation.Length > 200)
        {
            throw new ArgumentException(
                "Storage location must be a non-empty logical label of at most 200 characters.",
                nameof(storageLocation));
        }

        var artifact = new QuestionObservationArtifact
        {
            ArtifactName = artifactName,
            SourceConversationId = sourceConversationId,
            ProposalId = proposalId,
            SourceQuestionId = sourceQuestionId,
            StorageLocation = trimmedLocation,
            ApprovedAt = approvedAt,
            RawInput = content.RawInput,
            CoreObservationQuestion = content.CoreObservationQuestion,
            Context = content.Context,
            AssumptionsInterpretations = content.AssumptionsInterpretations,
            Unknowns = content.Unknowns,
            PrimaryResearchQuestion = content.PrimaryResearchQuestion,
            Scope = content.Scope,
            OpenClarifications = content.OpenClarifications
        };

        foreach (var evidence in content.EvidenceItems)
        {
            artifact._evidenceItems.Add(new FormulationEvidence(
                artifact.Id,
                evidence.Claim,
                evidence.Provenance,
                evidence.SourceReference));
        }

        foreach (var question in content.RelatedQuestions)
        {
            artifact._relatedQuestions.Add(new RelatedResearchQuestion(artifact.Id, question));
        }

        return artifact;
    }
}
