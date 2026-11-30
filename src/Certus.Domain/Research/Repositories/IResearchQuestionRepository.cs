using Certus.Domain.Research.Aggregates;

namespace Certus.Domain.Research.Repositories;

public interface IResearchQuestionRepository
{
    Task<IReadOnlyList<ResearchQuestion>> GetAllAsync();
    Task<ResearchQuestion?> GetByIdAsync(Guid id);
    Task AddAsync(ResearchQuestion question);
    Task<int> SaveChangesAsync();
}
