using Certus.Application.Research.DTOs;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Repositories;

namespace Certus.Application.Research;

public sealed class ResearchQuestionService : IResearchQuestionService
{
    private readonly IResearchQuestionRepository _repository;
    private readonly SemaphoreSlim _storeGate = new(1, 1);

    public ResearchQuestionService(IResearchQuestionRepository repository)
    {
        _repository = repository;
    }

    public Task<ResearchQuestionDto> CreateAsync(string questionText) =>
        RunStoreOperationAsync(async () =>
        {
            var question = new ResearchQuestion(questionText);
            await _repository.AddAsync(question);
            await _repository.SaveChangesAsync();
            return Map(question);
        });

    public Task<IReadOnlyList<ResearchQuestionDto>> GetAllAsync() =>
        RunStoreOperationAsync<IReadOnlyList<ResearchQuestionDto>>(async () =>
        {
            var questions = await _repository.GetAllAsync();
            return questions.Select(Map).ToList();
        });

    public Task<ResearchQuestionDto?> GetByIdAsync(Guid id) =>
        RunStoreOperationAsync<ResearchQuestionDto?>(async () =>
        {
            var question = await _repository.GetByIdAsync(id);
            return question is null ? null : Map(question);
        });

    private async Task<T> RunStoreOperationAsync<T>(Func<Task<T>> operation)
    {
        await _storeGate.WaitAsync();
        try
        {
            return await operation();
        }
        finally
        {
            _storeGate.Release();
        }
    }

    private static ResearchQuestionDto Map(ResearchQuestion question) =>
        new(question.Id, question.QuestionText, question.CreatedAt);
}
