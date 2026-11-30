using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;
using Certus.Domain.Research.Repositories;
using Certus.Infrastructure.Persistence.Repositories.Research;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Certus.IntegrationTests.Research;

public class ResearchConversationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ResearchConversationIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ResearchConversationIntegration_FreshScope_Should_RetainMessagesAndApprovedArtifact()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An idea that survives a fresh scope");
        conversation.Complete(ResearchConversationOutcome.DraftsReady);
        var artifact = QuestionObservationArtifact.CreateApproved(
            "Approved observation",
            conversation.Id,
            Guid.NewGuid(),
            null,
            "Research backlog",
            Content(),
            DateTime.UtcNow);

        using (var creationScope = _factory.Services.CreateScope())
        {
            var conversations = creationScope.ServiceProvider
                .GetRequiredService<IResearchConversationRepository>();
            var artifacts = creationScope.ServiceProvider
                .GetRequiredService<IQuestionObservationArtifactRepository>();
            await conversations.AddAsync(conversation);
            await artifacts.AddAsync(artifact);
            await conversations.SaveChangesAsync();
            await artifacts.SaveChangesAsync();
        }

        using var retrievalScope = _factory.Services.CreateScope();
        var conversationRepository = retrievalScope.ServiceProvider
            .GetRequiredService<IResearchConversationRepository>();
        var artifactRepository = retrievalScope.ServiceProvider
            .GetRequiredService<IQuestionObservationArtifactRepository>();
        var loadedConversation = await conversationRepository.GetByIdAsync(conversation.Id);
        var loadedArtifact = await artifactRepository.GetByIdAsync(artifact.Id);

        loadedConversation.Should().NotBeNull();
        loadedConversation!.Messages.Should().ContainSingle()
            .Which.Content.Should().Be("An idea that survives a fresh scope");
        loadedArtifact.Should().NotBeNull();
        loadedArtifact!.SourceConversationId.Should().Be(conversation.Id);
    }

    [Fact]
    public async Task ResearchConversationIntegration_HostRestart_Should_RetainConversation()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var firstHost = new CustomWebApplicationFactory(connection);
        await firstHost.InitializeAsync();
        var conversation = new ResearchConversation();
        conversation.BeginExchange("An idea that survives a host restart");
        using (var creationScope = firstHost.Services.CreateScope())
        {
            var repository = creationScope.ServiceProvider
                .GetRequiredService<IResearchConversationRepository>();
            await repository.AddAsync(conversation);
            await repository.SaveChangesAsync();
        }

        await firstHost.DisposeAsync();

        var restartedHost = new CustomWebApplicationFactory(connection);
        await restartedHost.InitializeAsync();
        try
        {
            using var retrievalScope = restartedHost.Services.CreateScope();
            var repository = retrievalScope.ServiceProvider
                .GetRequiredService<IResearchConversationRepository>();
            var loaded = await repository.GetByIdAsync(conversation.Id);

            loaded.Should().NotBeNull();
            loaded!.InitialRawInput.Should().Be("An idea that survives a host restart");
        }
        finally
        {
            await restartedHost.DisposeAsync();
        }
    }

    private static QuestionObservationContent Content() =>
        new(
            "An idea that survives a fresh scope",
            "Core observation",
            "Context",
            [],
            "Assumptions",
            "Unknowns",
            "What is the primary question?",
            [],
            "Scope",
            "No remaining clarification.");
}
