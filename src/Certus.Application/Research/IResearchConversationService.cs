using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;

namespace Certus.Application.Research;

public interface IResearchConversationService
{
    Task<IReadOnlyList<ResearchConversation>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ResearchConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ResearchConversation> CreateAsync(Guid? sourceQuestionId, CancellationToken cancellationToken = default);
    Task<ResearchConversation> SendMessageAsync(
        Guid conversationId,
        string content,
        CancellationToken cancellationToken = default);
    Task<ResearchConversation> ResumeAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task<SharedContextReference> AddFileContextAsync(
        Guid conversationId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default);
    Task<SharedContextReference> AddUrlContextAsync(
        Guid conversationId,
        Uri url,
        CancellationToken cancellationToken = default);
    Task<QuestionObservationArtifact> ApproveProposalAsync(
        Guid conversationId,
        Guid proposalId,
        string artifactName,
        string storageLocation,
        CancellationToken cancellationToken = default);
    Task RejectProposalAsync(
        Guid conversationId,
        Guid proposalId,
        CancellationToken cancellationToken = default);
}
