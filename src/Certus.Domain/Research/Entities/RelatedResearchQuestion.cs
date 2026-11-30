using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Entities;

public sealed class RelatedResearchQuestion : Entity
{
    public Guid ArtifactId { get; private set; }
    public string QuestionText { get; private set; } = string.Empty;

    private RelatedResearchQuestion() { }

    internal RelatedResearchQuestion(Guid artifactId, string questionText)
        : base(Guid.NewGuid())
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(questionText);
        ArtifactId = artifactId;
        QuestionText = questionText;
    }
}
