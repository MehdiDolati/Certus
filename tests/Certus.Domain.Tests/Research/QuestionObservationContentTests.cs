using Certus.Domain.Research.ValueObjects;
using FluentAssertions;

namespace Certus.Domain.Tests.Research;

public class QuestionObservationContentTests
{
    [Fact]
    public void QuestionObservationContent_NullRequiredValues_Should_RejectConstruction()
    {
        var nullInput = () => Create(null!, [], []);
        var nullEvidence = () => Create("An initial idea", null!, []);
        var nullRelatedQuestions = () => Create("An initial idea", [], null!);

        nullInput.Should().Throw<ArgumentNullException>().WithParameterName("rawInput");
        nullEvidence.Should().Throw<ArgumentNullException>().WithParameterName("evidenceItems");
        nullRelatedQuestions.Should().Throw<ArgumentNullException>().WithParameterName("relatedQuestions");
    }

    private static QuestionObservationContent Create(
        string rawInput,
        IReadOnlyList<QuestionObservationEvidence> evidenceItems,
        IReadOnlyList<string> relatedQuestions) =>
        new(
            rawInput,
            "A core observation",
            "Researcher-provided context",
            evidenceItems,
            "An interpretation",
            "An unknown",
            "How does the observation vary?",
            relatedQuestions,
            "Compare defined sessions",
            "Which sessions should be compared?");
}
