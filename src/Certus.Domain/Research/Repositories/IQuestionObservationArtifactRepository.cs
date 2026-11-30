using Certus.Domain.Research.Aggregates;

namespace Certus.Domain.Research.Repositories;

public interface IQuestionObservationArtifactRepository
{
    Task<QuestionObservationArtifact?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<QuestionObservationArtifact>> GetByConversationIdAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default);
    Task AddAsync(QuestionObservationArtifact artifact, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
