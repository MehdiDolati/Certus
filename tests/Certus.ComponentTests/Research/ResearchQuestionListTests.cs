using Bunit;
using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;

namespace Certus.ComponentTests.Research;

public class ResearchQuestionListTests : TestContext
{
    [Fact]
    public void ResearchQuestionList_WithSavedQuestions_Should_ShowReadableItems()
    {
        var first = Question("First saved question");
        var second = Question("Second saved question");
        var service = ConfigureService(new[] { first, second });

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();

        cut.FindAll(".question-list-item").Should().HaveCount(2);
        cut.FindAll(".question-list-item a").Select(anchor => anchor.GetAttribute("href"))
            .Should().Contain(new[] { $"/research/questions/{first.Id}", $"/research/questions/{second.Id}" });
        service.Verify(instance => instance.GetAllAsync(), Times.Once);
    }

    [Fact]
    public void ResearchQuestionList_NoSavedQuestions_Should_ShowEmptyState()
    {
        ConfigureService(Array.Empty<ResearchQuestionDto>());

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();

        cut.Markup.Should().Contain("No research questions yet");
        cut.Markup.Should().Contain("record your first question");
    }

    [Fact]
    public void ResearchQuestionList_NewestFirst_Should_OrderByCreationTime()
    {
        var newest = Question("Newest question", DateTime.UtcNow);
        var oldest = Question("Oldest question", DateTime.UtcNow.AddDays(-1));
        ConfigureService(new[] { newest, oldest });

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();

        cut.FindAll(".question-list-item a").Select(anchor => anchor.TextContent.Trim())
            .Should().ContainInOrder("Newest question", "Oldest question");
    }

    [Fact]
    public void ResearchQuestionList_RetrievalFailure_Should_ShowFailureNotEmptySuccess()
    {
        var service = new Mock<IResearchQuestionService>();
        service.Setup(instance => instance.GetAllAsync())
            .ThrowsAsync(new ResearchQuestionPersistenceException("read failed", new InvalidOperationException()));
        Services.AddMudServices();
        Services.AddSingleton(service.Object);
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();

        cut.Markup.Should().Contain("Research questions could not be loaded.");
        cut.Markup.Should().NotContain("No research questions yet");
    }

    private Mock<IResearchQuestionService> ConfigureService(IReadOnlyList<ResearchQuestionDto> questions)
    {
        var service = new Mock<IResearchQuestionService>();
        service.Setup(instance => instance.GetAllAsync()).ReturnsAsync(questions);
        Services.AddMudServices();
        Services.AddSingleton(service.Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
        return service;
    }

    private static ResearchQuestionDto Question(string text, DateTime? createdAt = null) =>
        new(Guid.NewGuid(), text, createdAt ?? DateTime.UtcNow);
}
