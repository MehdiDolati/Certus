using Certus.Application.Research.DTOs;
using FluentAssertions;

namespace Certus.Application.Tests.Research;

public class QuestionFormulationPortTests
{
    [Fact]
    public void QuestionFormulationPort_Request_Should_IncludeForexContext()
    {
        var marketContext = typeof(ResearchMarketContext);
        var requestMarketContext = typeof(QuestionFormulationRequest).GetProperty("MarketContext");

        requestMarketContext.Should().NotBeNull();
        requestMarketContext!.PropertyType.Should().Be(marketContext);
        Enum.GetValues<ResearchMarketContext>().Should().Contain(ResearchMarketContext.Forex);
    }

    [Fact]
    public void QuestionFormulationPort_Request_Should_SeparateSharedContextFromInstructions()
    {
        var requestType = typeof(QuestionFormulationRequest);
        var instructions = requestType.GetProperty("Instructions");
        var untrustedSharedContext = requestType.GetProperty("UntrustedSharedContext");

        instructions.Should().NotBeNull();
        instructions!.PropertyType.Should().Be(typeof(string));
        untrustedSharedContext.Should().NotBeNull();
        untrustedSharedContext!.PropertyType.Should()
            .Be(typeof(IReadOnlyList<ResearchSharedContextDto>));
    }
}
