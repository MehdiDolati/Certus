using System.Text.Json;
using Certus.BacklogImporter.GitHub;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.GitHub;

public class ReadClientTests
{
    [Fact]
    public async Task DiscoverEnvironment_UserOwnedProject_Should_ReturnExactProject()
    {
        var client = CreateClient((_, _) => Task.FromResult(Page(
            "User",
            [("PVT_user", "Certus")],
            false,
            null)));

        var environment = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        environment.Outcome.Should().Be(Certus.BacklogImporter.Models.ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_user");
    }

    [Fact]
    public async Task DiscoverEnvironment_OrganizationOwnedProject_Should_ReturnExactProject()
    {
        var client = CreateClient((_, _) => Task.FromResult(Page(
            "Organization",
            [("PVT_org", "Certus")],
            false,
            null)));

        var environment = await client.DiscoverEnvironmentAsync("CertusOrg/Certus", "Certus");

        environment.Outcome.Should().Be(Certus.BacklogImporter.Models.ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_org");
    }

    [Fact]
    public async Task DiscoverEnvironment_ProjectTitleMatch_Should_BeExact()
    {
        var client = CreateClient((_, _) => Task.FromResult(Page(
            "User",
            [("PVT_similar", "Certus Planning"), ("PVT_exact", "Certus")],
            false,
            null)));

        var environment = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        environment.Outcome.Should().Be(Certus.BacklogImporter.Models.ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_exact");
    }

    [Fact]
    public async Task DiscoverEnvironment_ProjectMissing_Should_ReturnNull()
    {
        var client = CreateClient((_, _) => Task.FromResult(Page(
            "User",
            [("PVT_other", "Other")],
            false,
            null)));

        var environment = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        environment.Outcome.Should().Be(Certus.BacklogImporter.Models.ReadOutcome.NotFound);
        environment.Value.Should().BeNull();
    }

    [Fact]
    public async Task DiscoverEnvironment_MultipleExactTitleMatches_Should_ThrowRatherThanChooseArbitrarily()
    {
        var client = CreateClient((_, _) => Task.FromResult(Page(
            "User",
            [("PVT_first", "Certus"), ("PVT_second", "Certus")],
            false,
            null)));

        var environment = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        environment.Outcome.Should().Be(Certus.BacklogImporter.Models.ReadOutcome.Ambiguous);
        environment.Value.Should().BeNull();
    }

    [Fact]
    public async Task DiscoverEnvironment_ProjectAfterFirstPage_Should_ContinueUsingEndCursor()
    {
        var requests = new List<IReadOnlyList<string>>();
        var client = CreateClient((arguments, _) =>
        {
            requests.Add(arguments);
            return Task.FromResult(requests.Count == 1
                ? Page("User", [("PVT_other", "Other")], true, "next-page")
                : Page("User", [("PVT_later", "Certus")], false, null));
        });

        var environment = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        environment.Outcome.Should().Be(Certus.BacklogImporter.Models.ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_later");
        requests.Should().HaveCount(2);
        requests[0].Single(argument => argument.StartsWith("query=", StringComparison.Ordinal))
            .Should().Contain("... on User")
            .And.Contain("... on Organization")
            .And.Contain("pageInfo")
            .And.NotContain("$project");
        requests[1].Should().Contain("after=next-page");
        requests.Should().OnlyContain(arguments =>
            arguments.Count >= 2 &&
            arguments[0] == "api" &&
            arguments[1] == "graphql");
        requests.SelectMany(arguments => arguments)
            .Should().NotContain("--method");
        requests.SelectMany(arguments => arguments)
            .Where(argument => argument.StartsWith("query=", StringComparison.Ordinal))
            .Should().OnlyContain(argument => !argument.Contains("mutation", StringComparison.Ordinal));
    }

    private static GitHubReadClient CreateClient(
        Func<IReadOnlyList<string>, CancellationToken, Task<string>> runGhAsync) =>
        new(runGhAsync);

    private static string Page(
        string ownerType,
        (string Id, string Title)[] projects,
        bool hasNextPage,
        string? endCursor) =>
        JsonSerializer.Serialize(new
        {
            data = new
            {
                repositoryOwner = new
                {
                    __typename = ownerType,
                    projectsV2 = new
                    {
                        nodes = projects.Select(project => new { id = project.Id, title = project.Title }),
                        pageInfo = new { hasNextPage, endCursor }
                    }
                }
            }
        });
}
