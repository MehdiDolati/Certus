using Bunit;
using Certus.Application.Research;
using Certus.Application.Research.Ports;
using Certus.Domain.Research.Aggregates;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;

namespace Certus.ComponentTests.Research;

public class ResearchConversationTests : TestContext
{
    [Fact]
    public void ResearchConversationDetail_NewConversation_Should_ShowForexAndDisclosureBeforeSubmission()
    {
        var conversation = new ResearchConversation();
        conversation.BeginExchange("A researcher idea");
        var service = new Mock<IResearchConversationService>();
        service.Setup(instance => instance.GetByIdAsync(
                conversation.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        Services.AddMudServices();
        Services.AddSingleton(service.Object);
        Services.AddSingleton(new Mock<IResearchQuestionService>().Object);
        Services.AddSingleton(new Mock<IResearchSharedContextProcessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchConversationDetail>(parameters =>
            parameters.Add(page => page.Id, conversation.Id));

        cut.Markup.Should().Contain("Forex");
        var disclosureIndex = cut.Markup.IndexOf("Before sending", StringComparison.OrdinalIgnoreCase);
        var submissionIndex = cut.Markup.IndexOf("Send message", StringComparison.OrdinalIgnoreCase);
        disclosureIndex.Should().BeGreaterThanOrEqualTo(0);
        submissionIndex.Should().BeGreaterThan(disclosureIndex);
    }

    [Fact]
    public void ResearchConversationDetail_RetrievalFailure_Should_ShowVisibleFailure()
    {
        var service = new Mock<IResearchConversationService>();
        service.Setup(instance => instance.GetByIdAsync(
                It.IsAny<Guid>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The conversation could not be loaded."));
        Services.AddMudServices();
        Services.AddSingleton(service.Object);
        Services.AddSingleton(new Mock<IResearchQuestionService>().Object);
        Services.AddSingleton(new Mock<IResearchSharedContextProcessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchConversationDetail>(parameters =>
            parameters.Add(page => page.Id, Guid.NewGuid()));

        cut.Markup.Should().Contain("could not be loaded");
        cut.Markup.Should().NotContain("Conversation loaded successfully");
    }
}
