using Certus.Application.Research.Exceptions;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories.Research;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence.Research;

public class ResearchConversationRepositoryTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private CertusDbContext _db = null!;
    private ResearchConversationRepository _repository = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new CertusDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        _repository = new ResearchConversationRepository(_db);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResearchConversationRepository_RoundTrip_Should_PreserveMessageOrderAndOutcome(bool readFromList)
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("Initial idea");
        conversation.AddResearcherMessage("A follow-up detail");
        conversation.AddAgentMessage("A clarification question");
        conversation.AddAgentMessage(
            "A proposal is ready.",
            [
                new ResearchConversationProposal(
                    new QuestionObservationContent(
                        "Initial idea",
                        "Core observation",
                        "Context",
                        [new QuestionObservationEvidence(
                            "Researcher-observed detail.",
                            EvidenceProvenance.UserReported,
                            null)],
                        "Assumptions",
                        "Unknowns",
                        "How does the observation vary?",
                        ["Is the variation session-dependent?"],
                        "Compare specified sessions.",
                        "No remaining clarification."),
                    FormulationReadiness.ReadyForReview)
            ]);
        conversation.AddSharedContextReference(new SharedContextReference(
            SharedContextKind.UploadedTextFile,
            "notes.md",
            null,
            "opaque-storage-key",
            "text/markdown",
            12,
            "sha256-value",
            ContentExtractionStatus.Ready));
        conversation.Complete(ResearchConversationOutcome.DraftsReady);

        await _repository.AddAsync(conversation);
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var loaded = readFromList
            ? (await _repository.GetAllAsync()).Should().ContainSingle().Which
            : await _repository.GetByIdAsync(conversation.Id);

        if (readFromList)
            _db.ChangeTracker.Entries().Should().BeEmpty();
        loaded.Should().NotBeNull();
        loaded!.Id.Should().Be(conversation.Id);
        loaded.Messages.Select(message => message.Content)
            .Should().ContainInOrder("Initial idea", "A follow-up detail", "A clarification question");
        loaded.Status.Should().Be(ResearchConversationStatus.Completed);
        loaded.Outcome.Should().Be(ResearchConversationOutcome.DraftsReady);
        loaded.Messages.SelectMany(message => message.Proposals)
            .Should().ContainSingle()
            .Which.Payload.EvidenceItems.Should().ContainSingle()
            .Which.Claim.Should().Be("Researcher-observed detail.");
        loaded.SharedContextReferences.Should().ContainSingle()
            .Which.StorageKey.Should().Be("opaque-storage-key");
    }

    [Fact]
    public async Task ResearchConversationRepository_GetAll_Should_OrderMostRecentlyUpdatedFirst()
    {
        var older = new ResearchConversation();
        older.BeginExchange("Older conversation");
        await _repository.AddAsync(older);
        await _repository.SaveChangesAsync();

        await Task.Delay(20);
        var newer = new ResearchConversation();
        newer.BeginExchange("Newer conversation");
        await _repository.AddAsync(newer);
        await _repository.SaveChangesAsync();

        var result = await _repository.GetAllAsync();

        result.Select(conversation => conversation.Id)
            .Should().ContainInOrder(newer.Id, older.Id);
    }

    [Fact]
    public async Task ResearchConversationRepository_TrackedConversation_Should_PersistNewMessage()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("Initial idea");
        await _repository.AddAsync(conversation);
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var loaded = await _repository.GetByIdAsync(conversation.Id);
        loaded.Should().NotBeNull();
        loaded!.AddResearcherMessage("Follow-up idea");
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var reloaded = await _repository.GetByIdAsync(conversation.Id);

        reloaded.Should().NotBeNull();
        reloaded!.Messages.Select(message => message.Content)
            .Should().ContainInOrder("Initial idea", "Follow-up idea");
    }

    [Fact]
    public async Task ResearchConversationRepository_RetrievalFailure_Should_ReportPersistenceFailure()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE ResearchConversations");

        var act = () => _repository.GetAllAsync();

        await act.Should().ThrowAsync<ResearchConversationPersistenceException>()
            .Where(exception => exception.InnerException != null);
    }

    [Fact]
    public async Task GetByIdAsync_QueryFails_Should_WrapSqliteException()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE ResearchConversations");

        var act = () => _repository.GetByIdAsync(Guid.NewGuid());

        var failure = await act.Should().ThrowAsync<ResearchConversationPersistenceException>();
        failure.Which.Message.Should().Be("Could not retrieve the research conversation.");
        failure.Which.InnerException.Should().BeOfType<SqliteException>();
    }

    [Fact]
    public async Task ResearchConversationRepository_SaveFailure_Should_ReportPersistenceFailure()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE ResearchConversations");
        await _repository.AddAsync(new ResearchConversation());

        var act = () => _repository.SaveChangesAsync();

        await act.Should().ThrowAsync<ResearchConversationPersistenceException>()
            .Where(exception => exception.InnerException != null);
    }

    [Fact]
    public async Task ResearchConversationRepository_ConcurrencyFailure_Should_IdentifyFailedEntry()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("Initial idea");
        await _repository.AddAsync(conversation);
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var loaded = await _repository.GetByIdAsync(conversation.Id);
        loaded.Should().NotBeNull();
        var message = loaded!.Messages.Single();
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM ResearchConversationMessages WHERE Id = {message.Id}");
        _db.Entry(message).Property(item => item.Content).CurrentValue = "Updated idea";
        _db.Entry(message).Property(item => item.Content).IsModified = true;

        var act = () => _repository.SaveChangesAsync();

        var exception = await act.Should().ThrowAsync<ResearchConversationPersistenceException>();
        exception.Which.Message.Should().Contain("ResearchConversationMessage");
        exception.Which.Message.Should().Contain(message.Id.ToString());
        exception.Which.Message.Should().Contain("state: Modified");
        exception.Which.InnerException.Should().BeOfType<DbUpdateConcurrencyException>();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
