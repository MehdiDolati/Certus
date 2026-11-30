namespace Certus.Application.Research.DTOs;

public sealed record QuestionFormulationRequest(
    Guid ConversationId,
    IReadOnlyList<QuestionFormulationTurn> ConversationHistory,
    string? SourceQuestion,
    string Instructions,
    IReadOnlyList<ResearchSharedContextDto> UntrustedSharedContext,
    ResearchMarketContext MarketContext,
    Guid? ClarificationProposalId = null);

public sealed record QuestionFormulationTurn(string Role, string Content);
