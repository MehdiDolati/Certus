using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Aggregates;

public class ResearchQuestion : AggregateRoot
{
    public string QuestionText { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    private ResearchQuestion() { }

    public ResearchQuestion(string questionText) : base(Guid.NewGuid())
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(questionText);

        QuestionText = questionText;
        CreatedAt = DateTime.UtcNow;
    }
}
