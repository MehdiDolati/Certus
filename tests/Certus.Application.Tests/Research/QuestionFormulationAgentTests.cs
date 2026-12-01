using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Domain.Research.Enums;
using FluentAssertions;

namespace Certus.Application.Tests.Research;

public class QuestionFormulationAgentTests
{
    [Fact]
    public void QuestionFormulationAgent_ValidDraft_Should_PassQualityGate()
    {
        const string rawInput = "  Does the range widen?\n  ";

        var result = new QuestionFormulationQualityGate().Validate(rawInput, Draft(rawInput));

        result.Readiness.Should().Be(FormulationReadiness.ReadyForReview);
    }

    [Fact]
    public void QuestionFormulationAgent_MaterialUnknown_Should_CreateAndResolveClarificationProposal()
    {
        const string rawInput = "Does the range widen?";
        var provisional = Draft(rawInput) with
        {
            Unknowns = "The market session is not specified.",
            OpenClarifications = "Which market session should be compared?",
            BlockingClarification = "Which market session should be compared?"
        };
        var gate = new QuestionFormulationQualityGate();

        var needsClarification = gate.Validate(rawInput, provisional);
        var ready = gate.Validate(rawInput, Draft(rawInput) with
        {
            Context = "The researcher specified the London session.",
            Unknowns = "No material unknowns remain.",
            OpenClarifications = "No blocking clarifications remain.",
            BlockingClarification = null
        });

        needsClarification.Readiness.Should().Be(FormulationReadiness.NeedsClarification);
        ready.Readiness.Should().Be(FormulationReadiness.ReadyForReview);
    }

    [Fact]
    public void QuestionFormulationAgent_RawInputMismatch_Should_RejectWithoutReadyProposal()
    {
        var draft = Draft("Normalized input");

        var act = () => new QuestionFormulationQualityGate()
            .Validate("  Original input  ", draft);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void QuestionFormulationAgent_MissingRequiredSection_Should_RejectMalformedResponse()
    {
        var draft = Draft("A raw idea") with { Scope = null! };

        var act = () => new QuestionFormulationQualityGate()
            .Validate("A raw idea", draft);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void QuestionFormulationAgent_UntraceableEvidence_Should_RejectQualityGate()
    {
        var draft = Draft("A raw idea") with
        {
            EvidenceItems =
            [
                new QuestionFormulationEvidenceDto(
                    "An external market claim.",
                    "Traceable",
                    null)
            ]
        };

        var act = () => new QuestionFormulationQualityGate()
            .Validate("A raw idea", draft);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void QuestionFormulationAgent_TraceableEvidenceFromSelectedSource_Should_PassAndPreserveProvenance()
    {
        const string source = "notes.md";
        var draft = Draft("A raw idea") with
        {
            EvidenceItems =
            [
                new QuestionFormulationEvidenceDto(
                    "The researcher reported this observation.",
                    "Traceable",
                    source)
            ]
        };

        var result = new QuestionFormulationQualityGate()
            .Validate("A raw idea", draft, new HashSet<string>(StringComparer.Ordinal) { source });

        result.Content.EvidenceItems.Should().ContainSingle()
            .Which.Should().Be(new Certus.Domain.Research.ValueObjects.QuestionObservationEvidence(
                "The researcher reported this observation.",
                EvidenceProvenance.Traceable,
                source));
    }

    [Fact]
    public void QuestionFormulationAgent_TraceableEvidenceFromUnselectedSource_Should_Reject()
    {
        var draft = Draft("A raw idea") with
        {
            EvidenceItems =
            [
                new QuestionFormulationEvidenceDto(
                    "An independently researched claim.",
                    "Traceable",
                    "unselected-source")
            ]
        };

        var act = () => new QuestionFormulationQualityGate()
            .Validate("A raw idea", draft, new HashSet<string>(StringComparer.Ordinal) { "notes.md" });

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*researcher-shared source*");
    }

    [Fact]
    public void QuestionFormulationAgent_MalformedEvidenceAndRelatedQuestions_Should_Reject()
    {
        var gate = new QuestionFormulationQualityGate();
        var missingEvidence = Draft("A raw idea") with { EvidenceItems = null! };
        var missingRelatedQuestions = Draft("A raw idea") with { RelatedQuestions = null! };
        var nullEvidenceItem = Draft("A raw idea") with { EvidenceItems = [null!] };
        var blankEvidenceClaim = Draft("A raw idea") with
        {
            EvidenceItems = [new QuestionFormulationEvidenceDto(" ", "UserReported", null)]
        };
        var invalidProvenance = Draft("A raw idea") with
        {
            EvidenceItems = [new QuestionFormulationEvidenceDto("A claim", "Unverified", null)]
        };
        var sourceOnUserReportedEvidence = Draft("A raw idea") with
        {
            EvidenceItems = [new QuestionFormulationEvidenceDto("A claim", "UserReported", "notes.md")]
        };
        var blankRelatedQuestion = Draft("A raw idea") with { RelatedQuestions = [" "] };

        Action[] invalidDrafts =
        [
            () => gate.Validate("A raw idea", missingEvidence),
            () => gate.Validate("A raw idea", missingRelatedQuestions),
            () => gate.Validate("A raw idea", nullEvidenceItem),
            () => gate.Validate("A raw idea", blankEvidenceClaim),
            () => gate.Validate("A raw idea", invalidProvenance),
            () => gate.Validate("A raw idea", sourceOnUserReportedEvidence),
            () => gate.Validate("A raw idea", blankRelatedQuestion)
        ];

        foreach (var invalidDraft in invalidDrafts)
        {
            invalidDraft.Should().Throw<InvalidOperationException>();
        }
    }

    [Fact]
    public void QuestionFormulationAgent_ClarificationWithoutMaterialFacts_Should_Reject()
    {
        var draft = Draft("A raw idea") with
        {
            Unknowns = "No material unknowns remain.",
            BlockingClarification = "Which session should be compared?"
        };

        var act = () => new QuestionFormulationQualityGate().Validate("A raw idea", draft);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*unresolved facts*");
    }

    [Fact]
    public void QuestionFormulationAgent_NullArguments_Should_Reject()
    {
        var gate = new QuestionFormulationQualityGate();

        var nullInput = () => gate.Validate(null!, Draft("A raw idea"));
        var nullDraft = () => gate.Validate("A raw idea", null!);

        nullInput.Should().Throw<ArgumentNullException>();
        nullDraft.Should().Throw<ArgumentNullException>();
    }

    private static QuestionFormulationDraft Draft(string rawInput) =>
        new(
            rawInput,
            "The observed range may widen.",
            "Researcher-provided chart observation.",
            [
                new QuestionFormulationEvidenceDto(
                    "The researcher observed a wider range.",
                    "UserReported",
                    null)
            ],
            "The difference may be session-related.",
            "The relevant session is not yet known.",
            "How does the observed range vary by session?",
            ["Does this differ by session?"],
            "Compare the specified sessions.",
            "Which sessions should be compared?",
            null);
}
