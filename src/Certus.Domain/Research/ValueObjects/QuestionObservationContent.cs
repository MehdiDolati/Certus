using Certus.Domain.Research.Enums;

namespace Certus.Domain.Research.ValueObjects;

public sealed class QuestionObservationContent
{
    public string RawInput { get; private set; } = string.Empty;
    public string CoreObservationQuestion { get; private set; } = string.Empty;
    public string Context { get; private set; } = string.Empty;
    public IReadOnlyList<QuestionObservationEvidence> EvidenceItems { get; private set; } = [];
    public string AssumptionsInterpretations { get; private set; } = string.Empty;
    public string Unknowns { get; private set; } = string.Empty;
    public string PrimaryResearchQuestion { get; private set; } = string.Empty;
    public IReadOnlyList<string> RelatedQuestions { get; private set; } = [];
    public string Scope { get; private set; } = string.Empty;
    public string OpenClarifications { get; private set; } = string.Empty;

    private QuestionObservationContent() { }

    public QuestionObservationContent(
        string rawInput,
        string coreObservationQuestion,
        string context,
        IReadOnlyList<QuestionObservationEvidence> evidenceItems,
        string assumptionsInterpretations,
        string unknowns,
        string primaryResearchQuestion,
        IReadOnlyList<string> relatedQuestions,
        string scope,
        string openClarifications)
    {
        RawInput = Required(rawInput, nameof(rawInput));
        CoreObservationQuestion = Required(coreObservationQuestion, nameof(coreObservationQuestion));
        Context = Required(context, nameof(context));
        EvidenceItems = evidenceItems ?? throw new ArgumentNullException(nameof(evidenceItems));
        AssumptionsInterpretations = Required(assumptionsInterpretations, nameof(assumptionsInterpretations));
        Unknowns = Required(unknowns, nameof(unknowns));
        PrimaryResearchQuestion = Required(primaryResearchQuestion, nameof(primaryResearchQuestion));
        RelatedQuestions = relatedQuestions ?? throw new ArgumentNullException(nameof(relatedQuestions));
        Scope = Required(scope, nameof(scope));
        OpenClarifications = Required(openClarifications, nameof(openClarifications));
    }

    private static string Required(string value, string parameterName) =>
        value ?? throw new ArgumentNullException(parameterName);
}

public sealed record QuestionObservationEvidence(
    string Claim,
    EvidenceProvenance Provenance,
    string? SourceReference);
