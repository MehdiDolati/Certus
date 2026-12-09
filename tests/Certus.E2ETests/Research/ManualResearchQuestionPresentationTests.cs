using System.Globalization;
using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

public class ManualResearchQuestionPresentationTests
{
    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Workflow_LayoutDirection_Should_KeepControlsFeedbackAndExactDetailUsable(string direction)
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        var saved = await fixture.SeedAsync(ManualResearchQuestionCreateTests.Sample);
        var before = await fixture.SavedAsync();
        await fixture.OpenAsync();
        await fixture.Page.EvaluateAsync("direction => { document.documentElement.dir = direction; }", direction);
        Assert.Equal(direction, await fixture.Page.Locator("form").EvaluateAsync<string>("element => getComputedStyle(element).direction"));

        await Expect(fixture.Draft).ToBeEditableAsync();
        await Expect(fixture.Save).ToBeEnabledAsync();
        await fixture.Save.ClickAsync();
        await Expect(fixture.Page.GetByText("A research question is required.", new() { Exact = true })).ToBeVisibleAsync();
        await fixture.Draft.FillAsync(ManualResearchQuestionCreateTests.Sample);
        Assert.Equal(ManualResearchQuestionCreateTests.Sample, await fixture.Draft.InputValueAsync());

        var link = fixture.Page.Locator($".question-list-item a[href='/research/questions/{saved.Id}']");
        await link.ClickAsync();

        await Expect(fixture.Detail).ToBeVisibleAsync();
        Assert.Equal(direction, await fixture.Detail.EvaluateAsync<string>("element => getComputedStyle(element).direction"));
        Assert.Equal(saved.QuestionText, await fixture.Detail.TextContentAsync());
        await Expect(fixture.Page.Locator("time")).ToHaveAttributeAsync("datetime", saved.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        Assert.Equal(before, await fixture.SavedAsync());
    }
}
