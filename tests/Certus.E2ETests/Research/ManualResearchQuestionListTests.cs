using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

public class ManualResearchQuestionListTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task List_InitialReadPending_Should_BlockSaveWithoutBlockingDraft(bool loadFails)
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        var earlier = await fixture.SeedAsync("Earlier question");
        await fixture.OpenAsync($"/research/questions/{earlier.Id}");
        var gate = fixture.Flow.HoldList(loadFails);
        await fixture.NavigateAsync("/research/questions");
        await gate.Entered.Task.WaitAsync(ManualResearchQuestionBrowserFixture.Timeout);

        const string draft = "  Manual save after loading?  ";
        await Expect(fixture.Draft).ToBeEditableAsync();
        await fixture.Draft.FillAsync(draft);
        await Expect(fixture.Save).ToBeDisabledAsync();
        var loadingNotice = fixture.Page.Locator("form p").Filter(new() { HasTextRegex = new Regex(@"(?i)(?=.*sav)(?=.*load).+") });
        await Expect(loadingNotice).ToBeVisibleAsync();
        await fixture.Page.Locator("form").DispatchEventAsync("submit");
        await fixture.RoundTripAsync();
        Assert.Equal(0, fixture.Flow.SaveAttempts);

        gate.Release();
        await Expect(fixture.Save).ToBeEnabledAsync();
        if (loadFails)
            await Expect(fixture.Page.GetByText("Research questions could not be loaded. Please try again.", new() { Exact = true })).ToBeVisibleAsync();
        else
            await Expect(fixture.Page.Locator(".question-list-item a")).ToHaveAttributeAsync("href", $"/research/questions/{earlier.Id}");
        await fixture.RoundTripAsync();
        Assert.Equal(draft, await fixture.Draft.InputValueAsync());
        Assert.Equal(0, fixture.Flow.SaveAttempts);

        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(1, fixture.Flow.SaveAttempts);
        Assert.Equal(0, fixture.Flow.Overlaps);
        Assert.Contains(await fixture.SavedAsync(), question => question.QuestionText == draft);
    }

    [Fact]
    public async Task List_DuplicateWording_Should_ShowSeparateLinksNewestFirst()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        const string text = "Same wording with distinct references";
        var older = await fixture.SeedAsync(text);
        await fixture.OpenAsync();
        await fixture.Draft.FillAsync(text);
        await fixture.Save.ClickAsync();
        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToBeVisibleAsync();

        var rows = await fixture.SavedAsync();
        Assert.Equal(2, rows.Length);
        Assert.Equal(older.Id, rows[1].Id);
        Assert.NotEqual(older.Id, rows[0].Id);
        Assert.True(rows[0].CreatedAt > rows[1].CreatedAt);
        Assert.All(rows, question => Assert.Equal(text, question.QuestionText));
        var links = fixture.Page.Locator(".question-list-item a");
        await Expect(links).ToHaveCountAsync(2);
        await Expect(links.Nth(0)).ToHaveAttributeAsync("href", $"/research/questions/{rows[0].Id}");
        await Expect(links.Nth(1)).ToHaveAttributeAsync("href", $"/research/questions/{older.Id}");
        Assert.Equal(rows, await fixture.SavedAsync());
    }

    [Fact]
    public async Task List_EmptyStore_Should_ShowHowToStart()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        await fixture.OpenAsync();

        await Expect(fixture.Page.GetByText("No research questions yet", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fixture.Page.GetByText("Use the form above to record your first question.", new() { Exact = true })).ToBeVisibleAsync();
        Assert.Empty(await fixture.SavedAsync());
    }

    [Fact]
    public async Task List_RefreshFailsAfterCommit_Should_ShowBothOutcomes()
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync();
        await fixture.OpenAsync();
        var refresh = fixture.Flow.HoldList(fail: true);
        refresh.Release();
        await fixture.Draft.FillAsync("Save succeeds even if the list fails");
        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fixture.Page.GetByText("Research questions could not be loaded. Please try again.", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(fixture.Page.GetByText("The research question was not saved. Please try again.", new() { Exact = true })).ToHaveCountAsync(0);
        Assert.Single(await fixture.SavedAsync());
    }
}
