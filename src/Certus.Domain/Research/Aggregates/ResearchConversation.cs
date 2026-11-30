using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Aggregates;

public sealed class ResearchConversation : AggregateRoot
{
    private readonly List<ResearchConversationMessage> _messages = [];
    private readonly List<SharedContextReference> _sharedContextReferences = [];

    public Guid? SourceQuestionId { get; private set; }
    public ResearchConversationStatus Status { get; private set; }
    public ResearchConversationOutcome? Outcome { get; private set; }
    public string? OutcomeRationale { get; private set; }
    public string? InitialRawInput { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyCollection<ResearchConversationMessage> Messages =>
        _messages.OrderBy(message => message.Sequence).ToArray();
    public IReadOnlyCollection<SharedContextReference> SharedContextReferences => _sharedContextReferences.AsReadOnly();

    private ResearchConversation() { }

    public ResearchConversation(Guid? sourceQuestionId = null)
        : base(Guid.NewGuid())
    {
        SourceQuestionId = sourceQuestionId;
        Status = ResearchConversationStatus.Open;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public void BeginExchange(string initialInput)
    {
        if (Status != ResearchConversationStatus.Open)
        {
            throw new InvalidOperationException("Only an open conversation can begin its first exchange.");
        }

        AddResearcherMessage(initialInput);
    }

    public ResearchConversationMessage AddResearcherMessage(string content)
    {
        EnsureInProgressOrOpen();
        ArgumentNullException.ThrowIfNull(content);

        if (Status == ResearchConversationStatus.Open)
        {
            Status = ResearchConversationStatus.InProgress;
        }

        if (InitialRawInput is null)
        {
            InitialRawInput = content;
        }

        var message = new ResearchConversationMessage(
            Id,
            NextSequence(),
            ResearchConversationMessageRole.Researcher,
            content);
        _messages.Add(message);
        Touch();
        return message;
    }

    public ResearchConversationMessage AddAgentMessage(
        string content,
        IEnumerable<ResearchConversationProposal>? proposals = null)
    {
        EnsureInProgress();
        ArgumentNullException.ThrowIfNull(content);

        var message = new ResearchConversationMessage(
            Id,
            NextSequence(),
            ResearchConversationMessageRole.Agent,
            content);
        if (proposals is not null)
        {
            foreach (var proposal in proposals)
            {
                message.AddProposal(proposal);
            }
        }

        _messages.Add(message);
        Touch();
        return message;
    }

    public void AddSharedContextReference(SharedContextReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (reference.ExtractionStatus != ContentExtractionStatus.Ready)
        {
            throw new InvalidOperationException("Only successfully extracted content can be attached.");
        }

        if (_sharedContextReferences.Count >= 10)
        {
            throw new InvalidOperationException("A conversation cannot contain more than 10 shared-context references.");
        }

        var existingBytes = _sharedContextReferences.Sum(context => context.SizeBytes);
        if (reference.SizeBytes > 10 * 1024 * 1024 - existingBytes)
        {
            throw new InvalidOperationException("Combined shared content cannot exceed 10 MiB per conversation.");
        }

        reference.AttachTo(Id);
        _sharedContextReferences.Add(reference);
        Touch();
    }

    public void Complete(ResearchConversationOutcome outcome, string? rationale = null)
    {
        EnsureInProgress();
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        if (outcome == ResearchConversationOutcome.NotWorthPursuing
            && string.IsNullOrWhiteSpace(rationale))
        {
            throw new ArgumentException(
                "A not-worth-pursuing recommendation requires a rationale.",
                nameof(rationale));
        }

        Outcome = outcome;
        OutcomeRationale = outcome == ResearchConversationOutcome.NotWorthPursuing ? rationale : null;
        Status = ResearchConversationStatus.Completed;
        Touch();
    }

    public void Resume()
    {
        if (Status != ResearchConversationStatus.Completed)
        {
            throw new InvalidOperationException("Only a completed conversation can be resumed.");
        }

        Status = ResearchConversationStatus.InProgress;
        Touch();
    }

    public ResearchConversationProposal GetProposal(Guid proposalId)
    {
        var proposal = _messages
            .SelectMany(message => message.Proposals)
            .SingleOrDefault(item => item.ProposalId == proposalId);
        return proposal ?? throw new KeyNotFoundException("The proposal does not belong to this conversation.");
    }

    private void EnsureInProgressOrOpen()
    {
        if (Status is not (ResearchConversationStatus.Open or ResearchConversationStatus.InProgress))
        {
            throw new InvalidOperationException("A completed conversation must be resumed before it can continue.");
        }
    }

    private void EnsureInProgress()
    {
        if (Status != ResearchConversationStatus.InProgress)
        {
            throw new InvalidOperationException("The conversation must be in progress for this operation.");
        }
    }

    private long NextSequence() => _messages.Count == 0 ? 1 : _messages.Max(message => message.Sequence) + 1;

    private void Touch() => UpdatedAt = DateTime.UtcNow;
}
