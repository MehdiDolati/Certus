using Certus.Application.Research.DTOs;
using Certus.Infrastructure.Research;
using FluentAssertions;

namespace Certus.Infrastructure.Tests.Research;

public class UnavailableQuestionFormulationAgentTests
{
    [Fact]
    public async Task UnavailableAgent_RespondAsync_Should_FailExplicitly()
    {
        var agent = new UnavailableQuestionFormulationAgent();
        var request = new QuestionFormulationRequest(
            Guid.NewGuid(),
            [],
            null,
            "Instructions",
            [],
            ResearchMarketContext.Forex);

        var act = () => agent.RespondAsync(request, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*No question-formulation agent is configured*");
    }

    [Fact]
    public async Task UnavailableAgent_CancelledRequest_Should_PropagateCancellation()
    {
        var agent = new UnavailableQuestionFormulationAgent();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var request = new QuestionFormulationRequest(
            Guid.NewGuid(),
            [],
            null,
            "Instructions",
            [],
            ResearchMarketContext.Forex);

        var act = () => agent.RespondAsync(request, cancellationSource.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
