using System.Globalization;
using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

public class ManualResearchQuestionCreateTests
{
    internal const string Sample = "  Does a range break predict higher volatility?\nآیا تغییر دامنه نوسان را پیش‌بینی می‌کند؟  ";

    [Fact]
    public async Task Create_ValidDraft_Should_PersistExactTextAndShowDetail()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        await fixture.OpenAsync();
        await fixture.Draft.FillAsync(Sample);
        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToBeVisibleAsync();
        var saved = Assert.Single(await fixture.SavedAsync());
        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.Equal(Sample, saved.QuestionText);
        Assert.Equal(DateTimeKind.Utc, saved.CreatedAt.Kind);

        await fixture.Page.Locator(".question-list-item a").ClickAsync();
        await Expect(fixture.Detail).ToBeVisibleAsync();
        Assert.Equal(Sample, await fixture.Detail.TextContentAsync());
        await Expect(fixture.Page.Locator("time")).ToHaveAttributeAsync("datetime", saved.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t ")]
    public async Task Create_BlankDraft_Should_ShowValidationWithoutSaving(string text)
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        await fixture.OpenAsync();
        await fixture.Draft.FillAsync(text);
        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("A research question is required.", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(0, fixture.Flow.SaveAttempts);
        Assert.Empty(await fixture.SavedAsync());
    }

    [Fact]
    public async Task Create_PreCommitFailure_Should_KeepDraftAndSaveOnlyOnManualRetry()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        await fixture.OpenAsync();
        await fixture.Draft.FillAsync(Sample);
        fixture.Flow.FailSave = true;

        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("The research question was not saved. Please try again.", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(fixture.Save).ToBeEnabledAsync();
        Assert.Equal(Sample, await fixture.Draft.InputValueAsync());
        Assert.Empty(await fixture.SavedAsync());

        fixture.Flow.FailSave = false;
        await fixture.RoundTripAsync();
        Assert.Equal(1, fixture.Flow.SaveAttempts);
        Assert.Empty(await fixture.SavedAsync());

        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(2, fixture.Flow.SaveAttempts);
        Assert.Equal(Sample, Assert.Single(await fixture.SavedAsync()).QuestionText);
    }
}
