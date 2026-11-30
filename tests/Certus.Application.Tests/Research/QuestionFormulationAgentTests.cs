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
