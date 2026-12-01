using Certus.Application.Research.Exceptions;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.ValueObjects;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories.Research;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence.Research;

public class QuestionObservationArtifactRepositoryTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private CertusDbContext _db = null!;
    private QuestionObservationArtifactRepository _repository = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new CertusDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        _repository = new QuestionObservationArtifactRepository(_db);
    }

    [Fact]
    public async Task QuestionObservationArtifactRepository_Approval_Should_PersistArtifactForConversationAndProposal()
    {
        var conversation = new ResearchConversation();
        await _db.ResearchConversations.AddAsync(conversation);
        await _db.SaveChangesAsync();
        var artifact = QuestionObservationArtifact.CreateApproved(
            "Approved artifact",
            conversation.Id,
            Guid.NewGuid(),
            null,
            "Research backlog",
            Content(),
            DateTime.UtcNow);

        await _repository.AddAsync(artifact);
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var loaded = await _repository.GetByIdAsync(artifact.Id);

        loaded.Should().NotBeNull();
        loaded!.SourceConversationId.Should().Be(conversation.Id);
        loaded.ProposalId.Should().Be(artifact.ProposalId);
        loaded.StorageLocation.Should().Be("Research backlog");
        loaded.EvidenceItems.Should().ContainSingle()
            .Which.Provenance.ToString().Should().Be("UserReported");
        loaded.RelatedQuestions.Should().ContainSingle()
            .Which.QuestionText.Should().Be("Is the variation session-dependent?");
    }

    [Fact]
    public async Task QuestionObservationArtifactRepository_DuplicateApproval_Should_RejectDuplicateConversationProposal()
    {
        var conversation = new ResearchConversation();
        await _db.ResearchConversations.AddAsync(conversation);
        await _db.SaveChangesAsync();
        var proposalId = Guid.NewGuid();
        var first = Artifact(conversation.Id, proposalId);
        var duplicate = Artifact(conversation.Id, proposalId);
        await _repository.AddAsync(first);
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        await _repository.AddAsync(duplicate);

        var act = () => _repository.SaveChangesAsync();

        await act.Should().ThrowAsync<QuestionObservationArtifactPersistenceException>();
    }

    [Fact]
    public async Task QuestionObservationArtifactRepository_GetByConversationId_Should_OrderAndFilterArtifacts()
    {
        var conversation = new ResearchConversation();
        var unrelatedConversation = new ResearchConversation();
        await _db.ResearchConversations.AddRangeAsync(conversation, unrelatedConversation);
        await _db.SaveChangesAsync();

        var older = QuestionObservationArtifact.CreateApproved(
            "Older artifact",
            conversation.Id,
            Guid.NewGuid(),
            null,
            "Research backlog",
            Content(),
            DateTime.UtcNow.AddMinutes(-1));
        var newer = QuestionObservationArtifact.CreateApproved(
            "Newer artifact",
            conversation.Id,
            Guid.NewGuid(),
            null,
            "Research backlog",
            Content(),
            DateTime.UtcNow);
        await _repository.AddAsync(newer);
        await _repository.AddAsync(QuestionObservationArtifact.CreateApproved(
            "Unrelated artifact",
            unrelatedConversation.Id,
            Guid.NewGuid(),
            null,
            "Research backlog",
            Content(),
            DateTime.UtcNow));
        await _repository.AddAsync(older);
        await _repository.SaveChangesAsync();

        var result = await _repository.GetByConversationIdAsync(conversation.Id);

        result.Select(artifact => artifact.Id).Should().ContainInOrder(older.Id, newer.Id);
    }

    [Fact]
    public async Task QuestionObservationArtifactRepository_RetrievalFailure_Should_ReportPersistenceFailure()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE QuestionObservationArtifacts");

        var getById = () => _repository.GetByIdAsync(Guid.NewGuid());
        var getByConversationId = () => _repository.GetByConversationIdAsync(Guid.NewGuid());

        await getById.Should().ThrowAsync<QuestionObservationArtifactPersistenceException>()
            .Where(exception => exception.InnerException != null);
        await getByConversationId.Should().ThrowAsync<QuestionObservationArtifactPersistenceException>()
            .Where(exception => exception.InnerException != null);
    }

    private static QuestionObservationArtifact Artifact(Guid conversationId, Guid proposalId) =>
        QuestionObservationArtifact.CreateApproved(
            "Approved artifact",
            conversationId,
            proposalId,
            null,
            "Research backlog",
            Content(),
            DateTime.UtcNow);

    private static QuestionObservationContent Content() =>
        new(
            "Initial idea",
            "Core observation",
            "Context",
            [new("Researcher-observed detail.", Certus.Domain.Research.Enums.EvidenceProvenance.UserReported, null)],
            "Assumptions",
            "Unknowns",
            "Primary question?",
            ["Is the variation session-dependent?"],
            "Scope",
            "No remaining clarification.");

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
