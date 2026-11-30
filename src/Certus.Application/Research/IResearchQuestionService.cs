using Certus.Application.Research.DTOs;

namespace Certus.Application.Research;

public interface IResearchQuestionService
{
    Task<ResearchQuestionDto> CreateAsync(string questionText);
    Task<IReadOnlyList<ResearchQuestionDto>> GetAllAsync();
    Task<ResearchQuestionDto?> GetByIdAsync(Guid id);
}
