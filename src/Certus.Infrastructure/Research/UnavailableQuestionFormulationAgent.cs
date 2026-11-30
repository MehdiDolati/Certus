using Certus.Application.Research.DTOs;
using Certus.Application.Research.Ports;

namespace Certus.Infrastructure.Research;

public sealed class UnavailableQuestionFormulationAgent : IQuestionFormulationAgent
{
    public Task<QuestionFormulationResult> RespondAsync(
        QuestionFormulationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException(
            "No question-formulation agent is configured. Register a deployment-supplied IQuestionFormulationAgent adapter.");
    }
}
