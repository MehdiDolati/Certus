using Certus.Domain.Research.Aggregates;

namespace Certus.Domain.Research.Repositories;

public interface IResearchConversationRepository
{
    Task<IReadOnlyList<ResearchConversation>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ResearchConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(ResearchConversation conversation, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
