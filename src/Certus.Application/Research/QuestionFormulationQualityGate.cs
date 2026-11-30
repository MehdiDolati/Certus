using Certus.Application.Research.DTOs;
using Certus.Domain.Research.Enums;
using Certus.Domain.Research.ValueObjects;

namespace Certus.Application.Research;

public sealed class QuestionFormulationQualityGate
{
    public QuestionFormulationValidationResult Validate(
        string initialRawInput,
        QuestionFormulationDraft draft,
        IReadOnlySet<string>? allowedSourceReferences = null)
    {
        ArgumentNullException.ThrowIfNull(initialRawInput);
        ArgumentNullException.ThrowIfNull(draft);

        if (!string.Equals(initialRawInput, draft.RawInput, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The formulation did not preserve the initial raw input exactly.");
        }

        RequireSection(draft.CoreObservationQuestion, nameof(draft.CoreObservationQuestion));
        RequireSection(draft.Context, nameof(draft.Context));
        RequireSection(draft.AssumptionsInterpretations, nameof(draft.AssumptionsInterpretations));
        RequireSection(draft.Unknowns, nameof(draft.Unknowns));
        RequireSection(draft.PrimaryResearchQuestion, nameof(draft.PrimaryResearchQuestion));
        RequireSection(draft.Scope, nameof(draft.Scope));
        RequireSection(draft.OpenClarifications, nameof(draft.OpenClarifications));

        var evidence = draft.EvidenceItems
            ?? throw new InvalidOperationException("The evidence section is required.");
        var relatedQuestions = draft.RelatedQuestions
            ?? throw new InvalidOperationException("The related-questions section is required.");
        var mappedEvidence = evidence.Select(item => MapEvidence(item, allowedSourceReferences)).ToArray();
        if (relatedQuestions.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException("Related questions cannot contain blank entries.");
        }

        var readiness = string.IsNullOrWhiteSpace(draft.BlockingClarification)
            ? FormulationReadiness.ReadyForReview
            : FormulationReadiness.NeedsClarification;

        if (readiness == FormulationReadiness.NeedsClarification
            && (!ContainsFact(draft.Unknowns) || !ContainsFact(draft.OpenClarifications)))
        {
            throw new InvalidOperationException(
                "A clarification-blocked proposal must identify unresolved facts and open clarifications.");
        }

        var content = new QuestionObservationContent(
            draft.RawInput,
            draft.CoreObservationQuestion,
            draft.Context,
            mappedEvidence,
            draft.AssumptionsInterpretations,
            draft.Unknowns,
            draft.PrimaryResearchQuestion,
            relatedQuestions,
            draft.Scope,
            draft.OpenClarifications);

        return new QuestionFormulationValidationResult(
            content,
            readiness,
            readiness == FormulationReadiness.NeedsClarification ? draft.BlockingClarification : null);
    }

    private static QuestionObservationEvidence MapEvidence(
        QuestionFormulationEvidenceDto evidence,
        IReadOnlySet<string>? allowedSourceReferences)
    {
        if (evidence is null || string.IsNullOrWhiteSpace(evidence.Claim))
        {
            throw new InvalidOperationException("Every evidence item must contain a claim.");
        }

        if (!Enum.TryParse<EvidenceProvenance>(evidence.Provenance, ignoreCase: true, out var provenance))
        {
            throw new InvalidOperationException("Every evidence item must have a recognized provenance.");
        }

        if (provenance == EvidenceProvenance.Traceable)
        {
            if (string.IsNullOrWhiteSpace(evidence.SourceReference))
            {
                throw new InvalidOperationException("Traceable evidence must name its source.");
            }

            if (allowedSourceReferences is null || !allowedSourceReferences.Contains(evidence.SourceReference))
            {
                throw new InvalidOperationException(
                    "Traceable evidence must refer to a researcher-shared source or a named Certus artifact.");
            }
        }

        if (provenance != EvidenceProvenance.Traceable
            && !string.IsNullOrWhiteSpace(evidence.SourceReference))
        {
            throw new InvalidOperationException(
                "Only traceable evidence may contain a source reference.");
        }

        return new QuestionObservationEvidence(
            evidence.Claim,
            provenance,
            evidence.SourceReference);
    }

    private static void RequireSection(string? value, string sectionName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"The required {sectionName} section is missing or blank.");
        }
    }

    private static bool ContainsFact(string text) =>
        !string.IsNullOrWhiteSpace(text)
        && !string.Equals(text.Trim(), "None", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(text.Trim(), "No material unknowns remain.", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(text.Trim(), "No blocking clarifications remain.", StringComparison.OrdinalIgnoreCase);
}

public sealed record QuestionFormulationValidationResult(
    QuestionObservationContent Content,
    FormulationReadiness Readiness,
    string? BlockingClarification);
