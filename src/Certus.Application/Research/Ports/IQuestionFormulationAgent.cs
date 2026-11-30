using Certus.Application.Research.DTOs;

namespace Certus.Application.Research.Ports;

public interface IQuestionFormulationAgent
{
    Task<QuestionFormulationResult> RespondAsync(
        QuestionFormulationRequest request,
        CancellationToken cancellationToken);
}
