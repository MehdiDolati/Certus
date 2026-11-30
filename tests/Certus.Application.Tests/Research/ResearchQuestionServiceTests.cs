using Certus.Application.Research;
using Certus.Application.Research.Exceptions;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Repositories;
using FluentAssertions;
using Moq;

namespace Certus.Application.Tests.Research;

public class ResearchQuestionServiceTests
{
    private readonly Mock<IResearchQuestionRepository> _repository = new();

    [Fact]
    public async Task CreateAsync_ValidText_Should_PersistAndReturnQuestion()
    {
        _repository.Setup(repository => repository.AddAsync(It.IsAny<ResearchQuestion>()))
            .Returns(Task.CompletedTask);
        _repository.Setup(repository => repository.SaveChangesAsync()).ReturnsAsync(1);
        var service = new ResearchQuestionService(_repository.Object);
        const string text = "  How does volatility change?  ";

        var result = await service.CreateAsync(text);

        result.Id.Should().NotBeEmpty();
        result.QuestionText.Should().Be(text);
        result.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        _repository.Verify(repository => repository.AddAsync(It.Is<ResearchQuestion>(
            question => question.QuestionText == text)), Times.Once);
        _repository.Verify(repository => repository.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_Should_MapRepositoryQuestions()
    {
        var question = new ResearchQuestion("How does volatility change?");
        _repository.Setup(repository => repository.GetAllAsync())
            .ReturnsAsync(new[] { question });
        var service = new ResearchQuestionService(_repository.Object);

        var result = await service.GetAllAsync();

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                question.Id,
                question.QuestionText,
                question.CreatedAt
            });
    }

    [Fact]
    public async Task GetByIdAsync_MissingQuestion_Should_ReturnNull()
    {
        _repository.Setup(repository => repository.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((ResearchQuestion?)null);
        var service = new ResearchQuestionService(_repository.Object);

        var result = await service.GetByIdAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [Fact]
    public async Task GetByIdAsync_ExistingQuestion_Should_MapQuestion()
    {
        var question = new ResearchQuestion("How does volatility change?");
        _repository.Setup(repository => repository.GetByIdAsync(question.Id))
            .ReturnsAsync(question);
        var service = new ResearchQuestionService(_repository.Object);

        var result = await service.GetByIdAsync(question.Id);

        result.Should().BeEquivalentTo(new
        {
            question.Id,
            question.QuestionText,
            question.CreatedAt
        });
    }

    [Fact]
    public async Task GetAllAsync_PersistenceFailure_Should_Propagate()
    {
        var exception = new ResearchQuestionPersistenceException("Could not retrieve questions.", new InvalidOperationException());
        _repository.Setup(repository => repository.GetAllAsync()).ThrowsAsync(exception);
        var service = new ResearchQuestionService(_repository.Object);

        var act = () => service.GetAllAsync();

        await act.Should().ThrowAsync<ResearchQuestionPersistenceException>()
            .Where(actual => actual == exception);
    }

    [Fact]
    public async Task CreateAsync_SaveFailure_Should_PropagateWithoutReturningSuccess()
    {
        var exception = new ResearchQuestionPersistenceException("save failed", new InvalidOperationException());
        _repository.Setup(repository => repository.AddAsync(It.IsAny<ResearchQuestion>()))
            .Returns(Task.CompletedTask);
        _repository.Setup(repository => repository.SaveChangesAsync()).ThrowsAsync(exception);
        var service = new ResearchQuestionService(_repository.Object);

        var act = () => service.CreateAsync("A valid question");

        await act.Should().ThrowAsync<ResearchQuestionPersistenceException>()
            .Where(actual => actual == exception);
    }

    [Fact]
    public async Task CreateAsync_WhitespaceText_Should_ThrowWithoutPersisting()
    {
        var service = new ResearchQuestionService(_repository.Object);

        var act = () => service.CreateAsync(" \t ");

        await act.Should().ThrowAsync<ArgumentException>();
        _repository.Verify(repository => repository.AddAsync(It.IsAny<ResearchQuestion>()), Times.Never);
    }
}
