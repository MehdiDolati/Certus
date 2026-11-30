using Bunit;
using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;

namespace Certus.ComponentTests.Research;

public class ResearchQuestionCreateTests : TestContext
{
    [Fact]
    public void ResearchQuestionCreate_ValidQuestion_Should_ShowSuccessAndSavedRecord()
    {
        const string text = "  How does volatility change?  ";
        var saved = Question(text);
        var service = ConfigureService();
        service.SetupSequence(instance => instance.GetAllAsync())
            .ReturnsAsync((IReadOnlyList<ResearchQuestionDto>)Array.Empty<ResearchQuestionDto>())
            .ReturnsAsync((IReadOnlyList<ResearchQuestionDto>)new[] { saved });
        service.Setup(instance => instance.CreateAsync(text)).ReturnsAsync(saved);

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();
        cut.Find("textarea").Input(text);
        cut.FindAll("button").Single(button => button.TextContent.Contains("Save question")).Click();

        cut.Markup.Should().Contain("Research question saved.");
        cut.Find(".question-list-item").TextContent.Should().Contain(text);
        cut.Find(".question-list-item a").GetAttribute("href")
            .Should().Be($"/research/questions/{saved.Id}");
    }

    [Fact]
    public void ResearchQuestionCreate_PreservedWhitespace_Should_RemainExact()
    {
        const string text = "  \nHow does volatility change?\n  ";
        var saved = Question(text);
        var service = ConfigureService();
        service.SetupSequence(instance => instance.GetAllAsync())
            .ReturnsAsync((IReadOnlyList<ResearchQuestionDto>)Array.Empty<ResearchQuestionDto>())
            .ReturnsAsync((IReadOnlyList<ResearchQuestionDto>)new[] { saved });
        service.Setup(instance => instance.CreateAsync(text)).ReturnsAsync(saved);

        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();
        cut.Find("textarea").Input(text);
        cut.FindAll("button").Single(button => button.TextContent.Contains("Save question")).Click();

        cut.Find(".question-list-item a").TextContent.Should().Contain(text);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t ")]
    public void ResearchQuestionCreate_EmptyOrWhitespace_Should_RequireQuestion(string text)
    {
        var service = ConfigureService();
        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();
        cut.Find("textarea").Input(text);
        cut.FindAll("button").Single(button => button.TextContent.Contains("Save question")).Click();

        cut.Markup.Should().Contain("A research question is required.");
        service.Verify(instance => instance.CreateAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void ResearchQuestionCreate_SaveFailure_Should_ShowFailureWithoutSuccess()
    {
        var service = ConfigureService();
        service.Setup(instance => instance.CreateAsync("A valid question?"))
            .ThrowsAsync(new ResearchQuestionPersistenceException("save failed", new InvalidOperationException()));
        var cut = RenderComponent<Certus.Dashboard.Components.Pages.ResearchQuestions>();
        cut.Find("textarea").Input("A valid question?");
        cut.FindAll("button").Single(button => button.TextContent.Contains("Save question")).Click();

        cut.Markup.Should().Contain("The research question was not saved.");
        cut.Markup.Should().NotContain("Research question saved.");
    }

    private Mock<IResearchQuestionService> ConfigureService()
    {
        var service = new Mock<IResearchQuestionService>();
        service.Setup(instance => instance.GetAllAsync())
            .ReturnsAsync((IReadOnlyList<ResearchQuestionDto>)Array.Empty<ResearchQuestionDto>());
        Services.AddMudServices();
        Services.AddSingleton(service.Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
        return service;
    }

    private static ResearchQuestionDto Question(string text) =>
        new(Guid.NewGuid(), text, DateTime.UtcNow);
}
