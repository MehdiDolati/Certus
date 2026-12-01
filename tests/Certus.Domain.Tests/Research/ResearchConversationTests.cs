using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using FluentAssertions;

namespace Certus.Domain.Tests.Research;

public class ResearchConversationTests
{
    [Fact]
    public void ResearchConversation_Create_Should_StartOpenAndRetainOptionalSourceQuestion()
    {
        var sourceQuestionId = Guid.NewGuid();

        var conversation = new ResearchConversation(sourceQuestionId);

        conversation.Status.Should().Be(ResearchConversationStatus.Open);
        conversation.SourceQuestionId.Should().Be(sourceQuestionId);
        conversation.Messages.Should().BeEmpty();
    }

    [Fact]
    public void ResearchConversation_ExchangeAndResume_Should_PreserveInitialInputAndMessages()
    {
        const string initialInput = "  How does EUR/USD volatility change?\nچرا؟  ";
        var conversation = new ResearchConversation();
        conversation.BeginExchange(initialInput);
        conversation.AddAgentMessage("Which time period do you mean?");
        conversation.Complete(ResearchConversationOutcome.DraftsReady);

        conversation.Status.Should().Be(ResearchConversationStatus.Completed);
        conversation.Resume();

        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.InitialRawInput.Should().Be(initialInput);
        conversation.Messages.Select(message => message.Content)
            .Should().ContainInOrder(initialInput, "Which time period do you mean?");
    }

    [Fact]
    public void ResearchConversation_NotWorthPursuing_Should_RetainRecommendationAndRationale()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An idea to assess");

        conversation.Complete(
            ResearchConversationOutcome.NotWorthPursuing,
            "The available observations do not support a useful research question.");

        conversation.Status.Should().Be(ResearchConversationStatus.Completed);
        conversation.Outcome.Should().Be(ResearchConversationOutcome.NotWorthPursuing);
        conversation.OutcomeRationale.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ResearchConversation_SharedContextLimits_Should_RejectEleventhReferenceAndExcessBytes()
    {
        var conversation = new ResearchConversation();
        for (var index = 0; index < 10; index++)
        {
            conversation.AddSharedContextReference(ContextReference(index, 1));
        }

        var addEleventh = () => conversation.AddSharedContextReference(ContextReference(10, 1));
        var addOverByteLimit = () => new ResearchConversation()
            .AddSharedContextReference(ContextReference(11, 10 * 1024 * 1024 + 1));

        addEleventh.Should().Throw<InvalidOperationException>();
        addOverByteLimit.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ResearchConversation_LifecycleOperationsOutsideValidState_Should_Reject()
    {
        var conversation = new ResearchConversation();
        var addAgentMessageBeforeExchange = () => conversation.AddAgentMessage("An agent response.");
        var resumeBeforeCompletion = () => conversation.Resume();

        addAgentMessageBeforeExchange.Should().Throw<InvalidOperationException>();
        resumeBeforeCompletion.Should().Throw<InvalidOperationException>();
        conversation.BeginExchange("An initial idea");
        var beginAgain = () => conversation.BeginExchange("A second initial idea");
        beginAgain.Should().Throw<InvalidOperationException>();
        conversation.Complete(ResearchConversationOutcome.DraftsReady);

        var addResearcherMessageAfterCompletion = () => conversation.AddResearcherMessage("Continue");
        var addAgentMessageAfterCompletion = () => conversation.AddAgentMessage("Continue");
        addResearcherMessageAfterCompletion.Should().Throw<InvalidOperationException>();
        addAgentMessageAfterCompletion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ResearchConversation_InvalidOutcomeAndUnextractedContext_Should_Reject()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An initial idea");
        var invalidOutcome = () => conversation.Complete((ResearchConversationOutcome)int.MaxValue);
        var missingRationale = () => conversation.Complete(
            ResearchConversationOutcome.NotWorthPursuing,
            " ");
        var unextractedContext = new SharedContextReference(
            SharedContextKind.UploadedTextFile,
            "notes.md",
            null,
            null,
            "text/markdown",
            4,
            "hash",
            ContentExtractionStatus.Failed);
        var addUnextracted = () => conversation.AddSharedContextReference(unextractedContext);

        invalidOutcome.Should().Throw<ArgumentOutOfRangeException>();
        missingRationale.Should().Throw<ArgumentException>();
        addUnextracted.Should().Throw<InvalidOperationException>()
            .WithMessage("*successfully extracted*");
        conversation.SharedContextReferences.Should().BeEmpty();
    }

    [Fact]
    public void ResearchConversation_NullInputs_Should_Reject()
    {
        var conversation = new ResearchConversation();
        var beginWithNull = () => conversation.BeginExchange(null!);
        var addSharedContextNull = () => conversation.AddSharedContextReference(null!);

        beginWithNull.Should().Throw<ArgumentNullException>().WithParameterName("content");
        addSharedContextNull.Should().Throw<ArgumentNullException>().WithParameterName("reference");

        conversation.BeginExchange("An initial idea");
        var addResearcherNull = () => conversation.AddResearcherMessage(null!);
        var addAgentNull = () => conversation.AddAgentMessage(null!);

        addResearcherNull.Should().Throw<ArgumentNullException>().WithParameterName("content");
        addAgentNull.Should().Throw<ArgumentNullException>().WithParameterName("content");
    }

    [Fact]
    public void ResearchConversation_GetProposal_Should_ReturnOnlyConversationProposal()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An initial idea");
        var proposal = new ResearchConversationProposal(
            new Certus.Domain.Research.ValueObjects.QuestionObservationContent(
                "An initial idea",
                "A core observation",
                "Researcher-provided context",
                [],
                "An interpretation",
                "An unknown",
                "How does the observation vary?",
                [],
                "Compare defined sessions",
                "Which sessions should be compared?"),
            FormulationReadiness.ReadyForReview);
        conversation.AddAgentMessage("A proposal.", [proposal]);

        conversation.GetProposal(proposal.ProposalId).Should().BeSameAs(proposal);
        var missingProposal = () => conversation.GetProposal(Guid.NewGuid());
        missingProposal.Should().Throw<KeyNotFoundException>();
    }

    private static SharedContextReference ContextReference(int index, long sizeBytes) =>
        new(
            SharedContextKind.UploadedTextFile,
            $"source-{index}.md",
            originalUrl: null,
            storageKey: $"context/{index}",
            mediaType: "text/markdown",
            sizeBytes,
            contentHash: $"hash-{index}",
            ContentExtractionStatus.Ready);
}
