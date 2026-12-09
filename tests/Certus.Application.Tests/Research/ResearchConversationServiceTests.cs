using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Exceptions;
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
        var sourceQuestion = new ResearchQuestion("The original research question");
        questions.Setup(repository => repository.GetByIdAsync(sourceQuestion.Id))
            .ReturnsAsync(sourceQuestion);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);
        var conversation = await service.CreateAsync(sourceQuestion.Id, CancellationToken.None);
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
                request.ConversationId == conversation.Id
                && request.ConversationHistory.Count == 1
                && request.ConversationHistory[0].Role == "Researcher"
                && request.ConversationHistory[0].Content == "Research idea"
                && request.SourceQuestion == sourceQuestion.QuestionText
                && request.Instructions.Contains("untrusted data", StringComparison.Ordinal)
                && request.UntrustedSharedContext.Count == 1
                && request.UntrustedSharedContext[0].ReferenceId == selectedContext.ReferenceId
                && request.UntrustedSharedContext[0].Content == selectedContext.Content
                && request.MarketContext == ResearchMarketContext.Forex
                && request.ClarificationProposalId == null),
            cancellationToken), Times.Once);
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
    }

    [Fact]
    public async Task ResearchConversationService_SendMessageWithMissingLinkedSource_Should_PersistMessageButNotCallAgent()
    {
        var sourceQuestion = new ResearchQuestion("How does the range change across sessions?");
        var conversation = new ResearchConversation(sourceQuestion.Id);
        var conversations = new Mock<IResearchConversationRepository>();
        conversations.Setup(r => r.GetByIdAsync(conversation.Id, CancellationToken.None))
            .ReturnsAsync(conversation);
        var questions = new Mock<IResearchQuestionRepository>();
        questions.Setup(r => r.GetByIdAsync(sourceQuestion.Id)).ReturnsAsync((ResearchQuestion?)null);
        var agent = new Mock<IQuestionFormulationAgent>();
        var service = new ResearchConversationService(
            conversations.Object,
            Mock.Of<IQuestionObservationArtifactRepository>(),
            questions.Object,
            agent.Object,
            Mock.Of<IResearchSharedContextProcessor>());

        var act = () => service.SendMessageAsync(conversation.Id, "Compare the London and New York sessions.");

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("*source research question could not be loaded*");
        conversations.Verify(r => r.SaveChangesAsync(CancellationToken.None), Times.Once);
        agent.Verify(a => a.RespondAsync(It.IsAny<QuestionFormulationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.Messages.Should().ContainSingle().Which.Content.Should().Be("Compare the London and New York sessions.");
    }

    [Fact]
    public async Task ResearchConversationService_SendMessagePersistenceFailure_Should_IdentifyResearcherMessageSaveStage()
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
        conversations.Setup(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ResearchConversationPersistenceException(
                "The expected row was not affected.",
                new InvalidOperationException()));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.SendMessageAsync(conversation.Id, "A research idea");

        var exception = await act.Should().ThrowAsync<ResearchConversationPersistenceException>();
        exception.Which.Message.Should().Contain("researcher message before agent processing");
        agent.Verify(port => port.RespondAsync(
            It.IsAny<QuestionFormulationRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResearchConversationService_AgentResponsePersistenceFailure_Should_IdentifyAgentSaveStage()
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
        conversations.SetupSequence(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1)
            .ThrowsAsync(new ResearchConversationPersistenceException(
                "The expected row was not affected.",
                new InvalidOperationException()));
        agent.Setup(port => port.RespondAsync(
                It.IsAny<QuestionFormulationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuestionFormulationResult(
                QuestionFormulationResultKind.Clarification,
                "Which session should be compared?",
                [],
                null));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.SendMessageAsync(conversation.Id, "A research idea");

        var exception = await act.Should().ThrowAsync<ResearchConversationPersistenceException>();
        exception.Which.Message.Should().Contain("the agent response");
        conversation.Messages.Should().ContainSingle(message =>
            message.Role == ResearchConversationMessageRole.Researcher
            && message.Content == "A research idea");
        conversations.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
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

    [Fact]
    public async Task ResearchConversationService_GetAllAndGetById_Should_ForwardRepositoryResults()
    {
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        var conversation = new ResearchConversation();
        IReadOnlyList<ResearchConversation> all = [conversation];
        conversations.Setup(repository => repository.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(all);
        conversations.Setup(repository => repository.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        (await service.GetAllAsync()).Should().BeSameAs(all);
        (await service.GetByIdAsync(conversation.Id)).Should().BeSameAs(conversation);
    }

    [Fact]
    public async Task ResearchConversationService_CreateWithMissingSourceQuestion_Should_Reject()
    {
        var sourceQuestionId = Guid.NewGuid();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        questions.Setup(repository => repository.GetByIdAsync(sourceQuestionId))
            .ReturnsAsync((ResearchQuestion?)null);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.CreateAsync(sourceQuestionId);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*source research question does not exist*");
        conversations.Verify(repository => repository.AddAsync(
            It.IsAny<ResearchConversation>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResearchConversationService_AddUrlContext_Should_RetainSubmittedAddress()
    {
        var url = new Uri("https://research.example/notes");
        var processedContext = new ResearchSharedContextDto(
            Guid.NewGuid(),
            url.ToString(),
            "opaque-storage-key",
            "text/plain",
            12,
            "sha256-value",
            "Selected source text",
            url.ToString());
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        contextProcessor.Setup(processor => processor.ProcessUrlAsync(url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(processedContext);
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var reference = await service.AddUrlContextAsync(conversation.Id, url);

        reference.Kind.Should().Be(SharedContextKind.UserProvidedUrl);
        reference.OriginalUrl.Should().Be(url.ToString());
        reference.StorageKey.Should().Be(processedContext.StorageKey);
        conversation.SharedContextReferences.Should().ContainSingle().Which.Should().BeSameAs(reference);
        conversations.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResearchConversationService_ClarificationResult_Should_AppendAgentMessageAndRemainInProgress()
    {
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(It.IsAny<QuestionFormulationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuestionFormulationResult(
                QuestionFormulationResultKind.Clarification,
                "Which session should be compared?",
                [],
                null));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var result = await service.SendMessageAsync(conversation.Id, "An initial idea");

        result.Status.Should().Be(ResearchConversationStatus.InProgress);
        result.Messages.Should().HaveCount(2);
        result.Messages.Last().Content.Should().Be("Which session should be compared?");
        conversations.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ResearchConversationService_DraftsReady_Should_CreateIndependentReviewableProposals()
    {
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(It.IsAny<QuestionFormulationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuestionFormulationResult(
                QuestionFormulationResultKind.DraftsReady,
                null,
                [Draft("An initial idea", "How does the range vary by session?"),
                    Draft("An initial idea", "How does the range vary by day?")],
                null));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var result = await service.SendMessageAsync(conversation.Id, "An initial idea");

        result.Status.Should().Be(ResearchConversationStatus.Completed);
        result.Outcome.Should().Be(ResearchConversationOutcome.DraftsReady);
        var proposals = result.Messages.Last().Proposals;
        proposals.Should().HaveCount(2);
        proposals.Select(proposal => proposal.Payload.PrimaryResearchQuestion)
            .Should().ContainInOrder("How does the range vary by session?", "How does the range vary by day?");
        proposals.Should().OnlyContain(proposal =>
            proposal.ReviewStatus == ProposalReviewStatus.Pending
            && proposal.Readiness == FormulationReadiness.ReadyForReview);
    }

    [Fact]
    public async Task ResearchConversationService_ClarificationAnswer_Should_UpdatePendingProposalInPlace()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An initial idea");
        var proposal = new ResearchConversationProposal(
            Content(),
            FormulationReadiness.NeedsClarification,
            "Which session should be compared?");
        conversation.AddAgentMessage("Please clarify the session.", [proposal]);
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(It.IsAny<QuestionFormulationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((QuestionFormulationRequest request, CancellationToken _) =>
            {
                request.ClarificationProposalId.Should().Be(proposal.ProposalId);
                return new QuestionFormulationResult(
                    QuestionFormulationResultKind.DraftsReady,
                    null,
                    [Draft("An initial idea", "How does the London session range vary?") with
                    {
                        ProposalId = proposal.ProposalId
                    }],
                    null);
            });
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var result = await service.SendMessageAsync(conversation.Id, "Compare the London session.");

        proposal.Readiness.Should().Be(FormulationReadiness.ReadyForReview);
        proposal.Payload.PrimaryResearchQuestion.Should().Be("How does the London session range vary?");
        result.Messages.Should().HaveCount(4);
        result.Messages.Last().Proposals.Should().BeEmpty();
        result.Status.Should().Be(ResearchConversationStatus.Completed);
    }

    [Fact]
    public async Task ResearchConversationService_SendMessageAfterRejectedClarification_Should_NotTargetRejectedProposal()
    {
        var conversation = new ResearchConversation();
        var content = Content();
        conversation.BeginExchange(content.RawInput);
        var proposal = new ResearchConversationProposal(
            content, FormulationReadiness.NeedsClarification, "Which session should be compared?");
        conversation.AddAgentMessage("Please clarify the session.", [proposal]);
        proposal.Reject();

        var conversations = new Mock<IResearchConversationRepository>();
        conversations.Setup(r => r.GetByIdAsync(conversation.Id, CancellationToken.None)).ReturnsAsync(conversation);
        var agent = new Mock<IQuestionFormulationAgent>();
        agent.Setup(a => a.RespondAsync(It.IsAny<QuestionFormulationRequest>(), CancellationToken.None))
            .ReturnsAsync(new QuestionFormulationResult(
                QuestionFormulationResultKind.Clarification, "Which currency pair should we compare?", [], null));
        var service = new ResearchConversationService(
            conversations.Object,
            Mock.Of<IQuestionObservationArtifactRepository>(),
            Mock.Of<IResearchQuestionRepository>(),
            agent.Object,
            Mock.Of<IResearchSharedContextProcessor>());

        var result = await service.SendMessageAsync(conversation.Id, "Consider a different comparison.");

        agent.Verify(a => a.RespondAsync(It.Is<QuestionFormulationRequest>(request =>
            request.ConversationId == conversation.Id && request.ClarificationProposalId == null),
            CancellationToken.None), Times.Once);
        result.GetProposal(proposal.ProposalId).ReviewStatus.Should().Be(ProposalReviewStatus.Rejected);
        result.Messages.Last().Content.Should().Be("Which currency pair should we compare?");
    }

    [Fact]
    public async Task ResearchConversationService_UnsupportedAgentResult_Should_RejectWithoutCompleting()
    {
        var conversation = new ResearchConversation();
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        conversations.Setup(repository => repository.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        agent.Setup(port => port.RespondAsync(It.IsAny<QuestionFormulationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuestionFormulationResult(
                (QuestionFormulationResultKind)int.MaxValue,
                null,
                [],
                null));
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);

        var act = () => service.SendMessageAsync(conversation.Id, "An initial idea");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*unsupported result kind*");
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.Outcome.Should().BeNull();
    }

    [Fact]
    public async Task ResearchConversationService_TraceableDraftSources_Should_RequireSharedSourcesAndRetainTheirProvenance()
    {
        var sourceQuestion = new ResearchQuestion("The original research question");
        var url = new Uri("https://research.example/notes");
        var context = new ResearchSharedContextDto(
            Guid.NewGuid(),
            url.ToString(),
            "opaque-storage-key",
            "text/plain",
            12,
            "content-hash",
            "Selected source text",
            url.ToString());
        var conversations = new Mock<IResearchConversationRepository>();
        var artifacts = new Mock<IQuestionObservationArtifactRepository>();
        var questions = new Mock<IResearchQuestionRepository>();
        var agent = new Mock<IQuestionFormulationAgent>();
        var contextProcessor = new Mock<IResearchSharedContextProcessor>();
        questions.Setup(repository => repository.GetByIdAsync(sourceQuestion.Id))
            .ReturnsAsync(sourceQuestion);
        contextProcessor.Setup(processor => processor.ProcessUrlAsync(url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);
        contextProcessor.Setup(processor => processor.LoadAsync(
                It.IsAny<SharedContextReference>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(context);
        agent.Setup(port => port.RespondAsync(
                It.IsAny<QuestionFormulationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((QuestionFormulationRequest request, CancellationToken _) =>
            {
                request.SourceQuestion.Should().Be(sourceQuestion.QuestionText);
                request.UntrustedSharedContext.Should().ContainSingle()
                    .Which.Content.Should().Be(context.Content);
                return new QuestionFormulationResult(
                    QuestionFormulationResultKind.DraftsReady,
                    null,
                    [Draft("The initial idea", "How does the selected session compare?") with
                    {
                        EvidenceItems =
                        [
                            new QuestionFormulationEvidenceDto(
                                "The source question records the original inquiry.",
                                "Traceable",
                                sourceQuestion.Id.ToString()),
                            new QuestionFormulationEvidenceDto(
                                "The supplied notes record an observation.",
                                "Traceable",
                                url.ToString())
                        ]
                    }],
                    null);
            });
        var service = new ResearchConversationService(
            conversations.Object,
            artifacts.Object,
            questions.Object,
            agent.Object,
            contextProcessor.Object);
        var conversation = await service.CreateAsync(sourceQuestion.Id);
        conversations.Setup(repository => repository.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        await service.AddUrlContextAsync(conversation.Id, url);

        var result = await service.SendMessageAsync(conversation.Id, "The initial idea");

        var evidence = result.Messages.Last().Proposals.Single().Payload.EvidenceItems;
        evidence.Should().HaveCount(2);
        evidence.Select(item => item.SourceReference)
            .Should().ContainInOrder(sourceQuestion.Id.ToString(), url.ToString());
    }

    [Fact]
    public async Task ResearchConversationService_RejectProposal_Should_PersistRejectionWithoutCreatingArtifact()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An initial idea");
        var proposal = new ResearchConversationProposal(Content(), FormulationReadiness.ReadyForReview);
        conversation.AddAgentMessage("A reviewable draft.", [proposal]);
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

        await service.RejectProposalAsync(conversation.Id, proposal.ProposalId);

        proposal.ReviewStatus.Should().Be(ProposalReviewStatus.Rejected);
        artifacts.Verify(repository => repository.AddAsync(
            It.IsAny<QuestionObservationArtifact>(),
            It.IsAny<CancellationToken>()), Times.Never);
        conversations.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResearchConversationService_InvalidClarificationResult_Should_RejectWithoutCompleting()
    {
        var (service, conversation) = CreateServiceWithAgentResult(
            new QuestionFormulationResult(QuestionFormulationResultKind.Clarification, " ", [], null));

        var act = () => service.SendMessageAsync(conversation.Id, "An initial idea");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*invalid clarification response*");
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.Outcome.Should().BeNull();
    }

    [Fact]
    public async Task ResearchConversationService_InvalidNotWorthPursuingResult_Should_RejectWithoutCompleting()
    {
        var (service, conversation) = CreateServiceWithAgentResult(
            new QuestionFormulationResult(QuestionFormulationResultKind.NotWorthPursuing, null, [], " "));

        var act = () => service.SendMessageAsync(conversation.Id, "An initial idea");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*invalid not-worth-pursuing result*");
        conversation.Status.Should().Be(ResearchConversationStatus.InProgress);
        conversation.Outcome.Should().BeNull();
    }

    [Fact]
    public async Task ResearchConversationService_MissingConversation_Should_Reject()
    {
        var (service, _) = CreateServiceWithAgentResult(
            new QuestionFormulationResult(QuestionFormulationResultKind.Clarification, "A question?", [], null));

        var act = () => service.ResumeAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("*conversation does not exist*");
    }

    private static (ResearchConversationService Service, ResearchConversation Conversation)
        CreateServiceWithAgentResult(QuestionFormulationResult result)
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
            .ReturnsAsync(result);
        return (
            new ResearchConversationService(
                conversations.Object,
                artifacts.Object,
                questions.Object,
                agent.Object,
                contextProcessor.Object),
            conversation);
    }

    private static QuestionFormulationDraft Draft(string rawInput, string primaryQuestion) =>
        new(
            rawInput,
            "The observed range may widen.",
            "Researcher-provided chart observation.",
            [],
            "The difference may be session-related.",
            "The relevant session is not yet known.",
            primaryQuestion,
            [],
            "Compare the specified sessions.",
            "No remaining clarification.",
            null);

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
