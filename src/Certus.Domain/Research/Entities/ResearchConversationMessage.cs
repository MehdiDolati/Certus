using Certus.Domain.Research.Enums;
using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Entities;

public sealed class ResearchConversationMessage : Entity
{
    private readonly List<ResearchConversationProposal> _proposals = [];

    public Guid ConversationId { get; private set; }
    public long Sequence { get; private set; }
    public ResearchConversationMessageRole Role { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public IReadOnlyCollection<ResearchConversationProposal> Proposals => _proposals.AsReadOnly();

    private ResearchConversationMessage() { }

    internal ResearchConversationMessage(
        Guid conversationId,
        long sequence,
        ResearchConversationMessageRole role,
        string content)
        : base(Guid.NewGuid())
    {
        ConversationId = conversationId;
        Sequence = sequence;
        Role = role;
        Content = content ?? throw new ArgumentNullException(nameof(content));
        CreatedAt = DateTime.UtcNow;
    }

    internal void AddProposal(ResearchConversationProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        if (Role != ResearchConversationMessageRole.Agent)
        {
            throw new InvalidOperationException("Only agent messages can contain proposals.");
        }

        proposal.AttachTo(ConversationId, Id);
        _proposals.Add(proposal);
    }
}
