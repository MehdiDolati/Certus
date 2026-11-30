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
