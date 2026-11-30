namespace Certus.Application.Research.DTOs;

public enum QuestionFormulationResultKind
{
    Clarification,
    DraftsReady,
    NotWorthPursuing
}

public sealed record QuestionFormulationResult(
    QuestionFormulationResultKind Kind,
    string? ClarificationQuestion,
    IReadOnlyList<QuestionFormulationDraft> Drafts,
    string? NotWorthPursuingRationale);
