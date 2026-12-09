using System.Globalization;
using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

public class ManualResearchQuestionDetailTests
{
    [Fact]
    public async Task Detail_KnownThenUnknownReference_Should_ShowExactRecordThenNotFound()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        var saved = await fixture.SeedAsync(ManualResearchQuestionCreateTests.Sample);
        var before = await fixture.SavedAsync();
        await fixture.OpenAsync($"/research/questions/{saved.Id}");

        await Expect(fixture.Detail).ToBeVisibleAsync();
        Assert.Equal(saved.QuestionText, await fixture.Detail.TextContentAsync());
        await Expect(fixture.Page.Locator("time")).ToHaveAttributeAsync("datetime", saved.CreatedAt.ToString("O", CultureInfo.InvariantCulture));

        await fixture.NavigateAsync($"/research/questions/{Guid.NewGuid()}");

        await Expect(fixture.Page.GetByText("This research question could not be found.", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fixture.Detail).ToHaveCountAsync(0);
        Assert.Equal(before, await fixture.SavedAsync());
    }

    [Fact]
    public async Task Detail_LoadFailureAfterKnownRecord_Should_NotShowMissingOrStaleDetail()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        var first = await fixture.SeedAsync("First question");
        var second = await fixture.SeedAsync("Another question");
        await fixture.OpenAsync($"/research/questions/{first.Id}");
        var failure = fixture.Flow.HoldDetail(second.Id, fail: true);
        failure.Release();

        await fixture.NavigateAsync($"/research/questions/{second.Id}");

        await Expect(fixture.Page.GetByText("The research question could not be loaded. Please try again.", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fixture.Page.GetByText("This research question could not be found.", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(fixture.Detail).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Detail_EarlierResponseCompletesLast_Should_NotReplaceActiveDetail(bool earlierFails)
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        var first = await fixture.SeedAsync("Earlier reference");
        var active = await fixture.SeedAsync("Active reference");
        await fixture.OpenAsync();
        var delayed = fixture.Flow.HoldDetail(first.Id, earlierFails);
        await fixture.NavigateAsync($"/research/questions/{first.Id}");
        await delayed.Entered.Task.WaitAsync(ManualResearchQuestionBrowserFixture.Timeout);
        await fixture.NavigateAsync($"/research/questions/{active.Id}");
        await Expect(fixture.Detail).ToHaveTextAsync(active.QuestionText);

        delayed.Release();
        await delayed.Finished.Task.WaitAsync(ManualResearchQuestionBrowserFixture.Timeout);
        await fixture.RoundTripAsync();

        Assert.Equal(0, await fixture.Page.GetByText("The research question could not be loaded. Please try again.", new() { Exact = true }).CountAsync());
        Assert.Equal(active.QuestionText, await fixture.Detail.TextContentAsync());
        Assert.Equal(0, fixture.Flow.Overlaps);
    }
}
