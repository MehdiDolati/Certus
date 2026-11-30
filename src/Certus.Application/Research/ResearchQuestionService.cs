using Certus.Application.Research.DTOs;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Repositories;

namespace Certus.Application.Research;

public sealed class ResearchQuestionService : IResearchQuestionService
{
    private readonly IResearchQuestionRepository _repository;

    public ResearchQuestionService(IResearchQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<ResearchQuestionDto> CreateAsync(string questionText)
    {
        var question = new ResearchQuestion(questionText);
        await _repository.AddAsync(question);
        await _repository.SaveChangesAsync();
        return Map(question);
    }

    public async Task<IReadOnlyList<ResearchQuestionDto>> GetAllAsync()
    {
        var questions = await _repository.GetAllAsync();
        return questions.Select(Map).ToList();
    }

    public async Task<ResearchQuestionDto?> GetByIdAsync(Guid id)
    {
        var question = await _repository.GetByIdAsync(id);
        return question is null ? null : Map(question);
    }

    private static ResearchQuestionDto Map(ResearchQuestion question) =>
        new(question.Id, question.QuestionText, question.CreatedAt);
}
