using Certus.Domain.Research.Aggregates;
using Certus.Application.Research.Exceptions;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories.Research;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence.Research;

public class ResearchQuestionRepositoryTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private CertusDbContext _db = null!;
    private ResearchQuestionRepository _repository = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new CertusDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        _repository = new ResearchQuestionRepository(_db);
    }

    [Fact]
    public async Task ResearchQuestionRepository_AddAndGetById_Should_PersistExactText()
    {
        const string text = "  Which factors affect USD/JPY?\nچرا؟  ";
        var question = new ResearchQuestion(text);

        await _repository.AddAsync(question);
        await _repository.SaveChangesAsync();

        var loaded = await _repository.GetByIdAsync(question.Id);
        loaded.Should().NotBeNull();
        loaded!.QuestionText.Should().Be(text);
        loaded.CreatedAt.Should().Be(question.CreatedAt);
    }

    [Fact]
    public async Task ResearchQuestionRepository_GetAll_Should_OrderNewestFirstAndAllowDuplicates()
    {
        var older = new ResearchQuestion("Same question");
        await Task.Delay(20);
        var newer = new ResearchQuestion("Same question");

        await _repository.AddAsync(older);
        await _repository.AddAsync(newer);
        await _repository.SaveChangesAsync();

        var result = await _repository.GetAllAsync();

        result.Select(question => question.Id).Should().ContainInOrder(newer.Id, older.Id);
        result.Select(question => question.QuestionText).Should().OnlyContain(text => text == "Same question");
        result.Select(question => question.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ResearchQuestionRepository_Model_Should_RequireColumnsAndNotUniqueQuestionText()
    {
        var entity = _db.Model.FindEntityType(typeof(ResearchQuestion));

        entity.Should().NotBeNull();
        entity!.FindPrimaryKey()!.Properties.Select(property => property.Name).Should().ContainSingle().Which.Should().Be(nameof(ResearchQuestion.Id));
        entity.FindProperty(nameof(ResearchQuestion.QuestionText))!.IsNullable.Should().BeFalse();
        entity.FindProperty(nameof(ResearchQuestion.CreatedAt))!.IsNullable.Should().BeFalse();
        entity.GetIndexes().Should().NotContain(index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(ResearchQuestion.QuestionText)));
    }

    [Fact]
    public async Task ResearchQuestionRepository_SaveFailure_Should_WrapDatabaseException()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE ResearchQuestions");
        await _repository.AddAsync(new ResearchQuestion("A question"));

        var act = () => _repository.SaveChangesAsync();

        await act.Should().ThrowAsync<ResearchQuestionPersistenceException>()
            .Where(exception => exception.InnerException != null);
    }

    [Fact]
    public async Task ResearchQuestionRepository_RetrievalFailure_Should_WrapDatabaseException()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE ResearchQuestions");

        var act = () => _repository.GetAllAsync();

        await act.Should().ThrowAsync<ResearchQuestionPersistenceException>()
            .Where(exception => exception.InnerException != null);
    }

    [Fact]
    public async Task ResearchQuestionRepository_GetByIdUnknown_Should_NotSubstituteSavedQuestion()
    {
        var known = new ResearchQuestion("A known question");
        await _repository.AddAsync(known);
        await _repository.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var missing = await _repository.GetByIdAsync(Guid.NewGuid());

        missing.Should().BeNull();
        (await _repository.GetAllAsync()).Select(question => question.Id).Should().Equal(known.Id);
    }

    [Fact]
    public async Task ResearchQuestionRepository_GetByIdFailure_Should_WrapDatabaseException()
    {
        await _db.Database.ExecuteSqlRawAsync("DROP TABLE ResearchQuestions");

        var act = () => _repository.GetByIdAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<ResearchQuestionPersistenceException>()
            .Where(exception => exception.InnerException != null);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
