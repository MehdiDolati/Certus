using Bunit;
using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;

namespace Certus.ComponentTests.Research;

public class ResearchQuestionDetailTests : TestContext
{
    [Fact]
    public void ResearchQuestionDetail_SavedQuestion_Should_ShowTextAndCreationDate()
    {
        const string text = "How does volatility change?";
        var question = CreateQuestion(text);
        ConfigureService(question);

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestionDetail>(parameters =>
            parameters.Add(page => page.Id, question.Id));

        cut.Find(".question-text").TextContent.Should().Be(text);
        cut.Find("time").GetAttribute("datetime").Should().Be(question.CreatedAt.ToString("O"));
        cut.Find("time").TextContent.Should().Be(question.CreatedAt.ToLocalTime().ToString("D"));
    }

    [Fact]
    public void ResearchQuestionDetail_LineBreaksAndUnicode_Should_RemainIntact()
    {
        const string text = "First line\nچرا نرخ ارز تغییر می‌کند؟\n  Last line  ";
        var question = CreateQuestion(text);
        ConfigureService(question);

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestionDetail>(parameters =>
            parameters.Add(page => page.Id, question.Id));

        cut.Find(".question-text").TextContent.Should().Be(text);
        cut.Find(".question-text").GetAttribute("style").Should().Contain("white-space: pre-wrap");
    }

    [Fact]
    public void ResearchQuestionDetail_RetrievalFailure_Should_ShowFailure()
    {
        var service = new Mock<IResearchQuestionService>();
        service.Setup(instance => instance.GetByIdAsync(It.IsAny<Guid>()))
            .ThrowsAsync(new ResearchQuestionPersistenceException("read failed", new InvalidOperationException()));
        ConfigureService(service.Object);

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestionDetail>(parameters =>
            parameters.Add(page => page.Id, Guid.NewGuid()));

        cut.Markup.Should().Contain("The research question could not be loaded.");
        cut.Markup.Should().NotContain("could not be found");
    }

    [Fact]
    public void ResearchQuestionDetail_QuestionDoesNotExist_Should_ShowNotFound()
    {
        var service = new Mock<IResearchQuestionService>();
        service.Setup(instance => instance.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((ResearchQuestionDto?)null);
        ConfigureService(service.Object);

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestionDetail>(parameters =>
            parameters.Add(page => page.Id, Guid.NewGuid()));

        cut.Markup.Should().Contain("This research question could not be found.");
        cut.Markup.Should().NotContain("could not be loaded");
    }

    private void ConfigureService(ResearchQuestionDto question)
    {
        var service = new Mock<IResearchQuestionService>();
        service.Setup(instance => instance.GetByIdAsync(question.Id)).ReturnsAsync(question);
        ConfigureService(service.Object);
    }

    private void ConfigureService(IResearchQuestionService service)
    {
        Services.AddMudServices();
        Services.AddSingleton(service);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static ResearchQuestionDto CreateQuestion(string text) =>
        new(Guid.NewGuid(), text, new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));
}
