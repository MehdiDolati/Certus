namespace Certus.Application.Research.DTOs;

public sealed record ResearchQuestionDto(Guid Id, string QuestionText, DateTime CreatedAt);
