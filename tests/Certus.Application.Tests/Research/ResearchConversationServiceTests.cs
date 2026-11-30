using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Ports;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;
using Certus.Domain.Research.Repositories;
using Certus.Infrastructure.Research;
using FluentAssertions;
using Moq;

namespace Certus.Application.Tests.Research;

public class ResearchConversationServiceTests
{
    [Fact]
    public async Task ResearchConversationService_SendMessage_Should_SendOnlySelectedContextAndPropagateCancellation()
    {
        using var cancellationSource = new CancellationTokenSource();
        var cancellationToken = cancellationSource.Token;
        var selectedContext = new ResearchSharedContextDto(
            Guid.NewGuid(),
            "notes.md",
            "opaque-storage-key",
            "text/markdown",
            12,
            "sha256-value",
            "Selected researcher notes.",
            null);
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);
        var conversation = await service.CreateAsync(null, CancellationToken.None);
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        contextProcessor.Setup(processor => processor.ProcessFileAsync(
                "notes.md",
                It.IsAny<Stream>(),
                cancellationToken))
            .ReturnsAsync(selectedContext);
        contextProcessor.Setup(processor => processor.LoadAsync(
                It.IsAny<SharedContextReference>(),
                cancellationToken))
            .ReturnsAsync(selectedContext);
        agent.Setup(port => port.RespondAsync(
                It.IsAny<QuestionFormulationRequest>(),
                cancellationToken))
            .ThrowsAsync(new OperationCanceledException(cancellationToken));

        await service.AddFileContextAsync(
            conversation.Id,
            "notes.md",
            new MemoryStream([1, 2, 3]),
            cancellationToken);
        var act = () => service.SendMessageAsync(conversation.Id, "Research idea", cancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        agent.Verify(port => port.RespondAsync(
            It.Is<QuestionFormulationRequest>(request =>
                request.UntrustedSharedContext.Count == 1
                && request.UntrustedSharedContext[0].ReferenceId == selectedContext.ReferenceId
                && request.MarketContext == ResearchMarketContext.Forex),
            cancellationToken), Times.Once);
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
    }

    [Fact]
    public async Task ResearchConversationService_AgentBudgetFailure_Should_PropagateWithoutReportingSuccess()
    {
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);
        var conversation = await service.CreateAsync(null, CancellationToken.None);
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(
                It.IsAny<QuestionFormulationRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The provider request budget was exceeded."));

        var act = () => service.SendMessageAsync(
            conversation.Id,
            "Research idea",
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*budget*");
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
    }

    [Fact]
    public async Task ResearchConversationService_CreateFromQuestion_Should_PreserveSourceQuestion()
    {
        var sourceQuestion = new ResearchQuestion("The original research question");
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        questions.Setup(repository => repository.GetByIdAsync(sourceQuestion.Id))
            .ReturnsAsync(sourceQuestion);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var conversation = await service.CreateAsync(sourceQuestion.Id);

        conversation.SourceQuestionId.Should().Be(sourceQuestion.Id);
        sourceQuestion.QuestionText.Should().Be("The original research question");
        conversations.Verify(repository => repository.AddAsync(
            It.Is<ResearchConversation>(created => created.SourceQuestionId == sourceQuestion.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResearchConversationService_NotWorthPursuing_Should_CompleteWithRecommendation()
    {
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(
                It.IsAny<QuestionFormulationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuestionFormulationResult(
                QuestionFormulationResultKind.NotWorthPursuing,
                null,
                [],
                "The proposed observation has no clear measurable comparison."));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var result = await service.SendMessageAsync(conversation.Id, "A research idea");

        result.Status.Should().Be(ResearchConversationStatus.Completed);
        result.Outcome.Should().Be(ResearchConversationOutcome.NotWorthPursuing);
        result.OutcomeRationale.Should().Be("The proposed observation has no clear measurable comparison.");
    }

    [Fact]
    public async Task ResearchConversationService_ApproveReadyProposal_Should_ApproveOnlySelectedProposal()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("Raw research idea");
        var proposal = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);
        var otherProposal = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);
        conversation.AddAgentMessage("Two proposals.", [proposal, otherProposal]);
        conversation.Complete(ResearchConversationOutcome.DraftsReady);
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        QuestionObservationArtifact? persistedArtifact = null;
        artifacts.Setup(repository => repository.AddAsync(
                It.IsAny<QuestionObservationArtifact>(),
                It.IsAny<CancellationToken>()))
            .Callback<QuestionObservationArtifact, CancellationToken>((artifact, _) => persistedArtifact = artifact)
            .Returns(Task.CompletedTask);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var artifact = await service.ApproveProposalAsync(
            conversation.Id,
            proposal.ProposalId,
            "Approved artifact",
            "Research backlog");

        artifact.Should().BeSameAs(persistedArtifact);
        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Approved);
        proposal.ApprovedArtifactId.Should().Be(artifact.Id);
        otherProposal.ReviewStatus.Should().Be(ProposalReviewStatus.Pending);
        conversation.Status.Should().Be(ResearchConversationStatus.Completed);
    }

    [Fact]
    public async Task ResearchConversationService_ApproveClarificationBlockedProposal_Should_RejectWithoutArtifact()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("Raw research idea");
        var proposal = new ResearchConversationProposal(
            Content(),
            FormulationReadiness.NeedsClarification,
            "Which market session should be compared?");
        conversation.AddAgentMessage("A clarification is required.", [proposal]);
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.ApproveProposalAsync(
            conversation.Id,
            proposal.ProposalId,
            "Blocked artifact",
            "Research backlog");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*cannot be approved*");
        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Pending);
        artifacts.Verify(repository => repository.AddAsync(
            It.IsAny<QuestionObservationArtifact>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResearchConversationService_ResumeCompletedConversation_Should_KeepPendingProposalAndHistory()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("Raw research idea");
        var proposal = new ResearchConversationProposal(
            Content(),
            FormulationReadiness.NeedsClarification,
            "Which market session should be compared?");
        conversation.AddAgentMessage("A clarification is required.", [proposal]);
        conversation.Complete(
            ResearchConversationOutcome.NotWorthPursuing,
            "Awaiting a material clarification.");
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var resumed = await service.ResumeAsync(conversation.Id);

        resumed.Status.Should().Be(ResearchConversationStatus.InProgress);
        resumed.Outcome.Should().Be(ResearchConversationOutcome.NotWorthPursuing);
        resumed.Messages.Should().HaveCount(2);
        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Pending);
    }

    [Fact]
    public async Task ResearchConversationService_AddContextAtReferenceLimit_Should_RejectBeforeProcessing()
    {
        var conversation = new ResearchConversation();
        for (var index = 0; index < 10; index++)
        {
            conversation.AddSharedContextReference(SharedContext(index.ToString(), 1));
        }

        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.AddFileContextAsync(
            conversation.Id,
            "notes.md",
            new MemoryStream([1]),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*more than 10*");
        contextProcessor.Verify(processor => processor.ProcessFileAsync(
            It.IsAny<string>(),
            It.IsAny<Stream>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResearchConversationService_AddContextPastByteLimit_Should_DeleteUnattachedContent()
    {
        var conversation = new ResearchConversation();
        conversation.AddSharedContextReference(SharedContext("first.md", 5 * 1024 * 1024));
        conversation.AddSharedContextReference(SharedContext("second.md", 5 * 1024 * 1024));
        var processedContext = new ResearchSharedContextDto(
            Guid.NewGuid(),
            "third.md",
            "opaque-storage-key",
            "text/markdown",
            1,
            "sha256-value",
            "x",
            null);
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        contextProcessor.Setup(processor => processor.ProcessFileAsync(
                "third.md",
                It.IsAny<Stream>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(processedContext);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.AddFileContextAsync(
            conversation.Id,
            "third.md",
            new MemoryStream([1]),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*10 MiB*");
        contextProcessor.Verify(processor => processor.DeleteAsync(
            processedContext,
            It.IsAny<CancellationToken>()), Times.Once);
        conversation.SharedContextReferences.Should().HaveCount(2);
    }

    [Fact]
    public async Task ResearchConversationService_UnavailableAgent_Should_FailWithoutCompletingConversation()
    {
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            new UnavailableQuestionFormulationAgent(),
            contextProcessor.Object);

        var act = () => service.SendMessageAsync(conversation.Id, "An idea");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*agent is configured*");
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.Outcome.Should().BeNull();
        conversation.Messages.Should().ContainSingle()
            .Which.Role.Should().Be(ResearchConversationMessageRole.Researcher);
    }

    [Fact]
    public async Task ResearchConversationService_MalformedAgentResult_Should_RejectWithoutCompletingConversation()
    {
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(
                It.IsAny<QuestionFormulationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuestionFormulationResult(
                QuestionFormulationResultKind.DraftsReady,
                null,
                null!,
                null));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.SendMessageAsync(conversation.Id, "An idea");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*no formulation proposals*");
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.Outcome.Should().BeNull();
        conversation.Messages.Should().ContainSingle()
            .Which.Role.Should().Be(ResearchConversationMessageRole.Researcher);
    }

    private static QuestionObservationContent Content() =>
        new(
            "Raw research idea",
            "Core observation",
            "Researcher-provided context",
            [],
            "Possible interpretations",
            "Material unknowns",
            "How does the observation vary?",
            [],
            "Compare the specified sessions",
            "No remaining clarification.");

    private static SharedContextReference SharedContext(string name, long sizeBytes) =>
        new(
            SharedContextKind.UploadedTextFile,
            name,
            null,
            $"storage-{name}",
            "text/markdown",
            sizeBytes,
            "sha256-value",
            ContentExtractionStatus.Ready);
}
