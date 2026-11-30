namespace Certus.Application.Research.DTOs;

public sealed record QuestionFormulationDraft(
    string RawInput,
    string CoreObservationQuestion,
    string Context,
    IReadOnlyList<QuestionFormulationEvidenceDto> EvidenceItems,
    string AssumptionsInterpretations,
    string Unknowns,
    string PrimaryResearchQuestion,
    IReadOnlyList<string> RelatedQuestions,
    string Scope,
    string OpenClarifications,
    string? BlockingClarification)
{
    public Guid? ProposalId { get; init; }
}

public sealed record QuestionFormulationEvidenceDto(
    string Claim,
    string Provenance,
    string? SourceReference);
