using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

public class ManualResearchQuestionProviderIndependenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManualWorkflow_WithoutAnAvailableProvider_Should_SaveListAndReadWithoutInvocations(bool providerConfigured)
    {
        await using var fixture = await ManualResearchQuestionBrowserFixture.StartAsync(providerConfigured);
        await fixture.OpenAsync();
        const string text = "Does observed volatility change after a range break?";
        await fixture.Draft.FillAsync(text);
        await fixture.Save.ClickAsync();

        await Expect(fixture.Page.GetByText("Research question saved.", new() { Exact = true })).ToBeVisibleAsync();
        var saved = Assert.Single(await fixture.SavedAsync());
        var path = $"/research/questions/{saved.Id}";
        await Expect(fixture.Page.Locator(".question-list-item a")).ToHaveAttributeAsync("href", path);

        await fixture.NavigateAsync(path);

        await Expect(fixture.Detail).ToHaveTextAsync(text);
        Assert.Empty(fixture.Providers.Attempts);
        Assert.Equal(saved, Assert.Single(await fixture.SavedAsync()));
    }
}
