using System.Text.Json;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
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

        environment.Outcome.Should().Be(ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_user");
    }

    [Fact]
    public async Task DiscoverEnvironment_UserOwnedProject_Should_ReadFieldsAndPassPreflight()
    {
        var requests = new List<IReadOnlyList<string>>();
        var client = CreateClient(
            (_, _) => Task.FromResult(Page("User", [("PVT_user", "Backlog Importer Test")], false, null)),
            requests);

        var result = await client.DiscoverEnvironmentAsync(
            "MehdiDolati/backlog-importer-test",
            "Backlog Importer Test");

        result.Outcome.Should().Be(ReadOutcome.Found);
        var environment = result.Value!;
        environment.IssueTypes.Options.Should().ContainSingle(option =>
            option.Name == "Epic" &&
            option.Id == "IT_epic" &&
            option.Availability == OptionAvailability.Available);
        environment.IssueTypes.Options.Should().ContainSingle(option =>
            option.Name == "Feature" &&
            option.Id == "IT_feature" &&
            option.Availability == OptionAvailability.Available);
        environment.IssueTypes.Options.Should().ContainSingle(option =>
            option.Name == "Task" &&
            option.Availability == OptionAvailability.Disabled);
        environment.NativePriority.Field.Id.Should().Be("42");
        environment.NativePriority.Options.Should().ContainSingle(option =>
            option.Name == "High" && option.Id == "202");
        environment.Status.Field.Id.Should().Be("PVTF_status");
        environment.Status.Options.Should().ContainSingle(option =>
            option.Name == "Backlog" && option.Id == "PVTFO_backlog");
        Preflight.Validate(environment, authenticated: true, repositoryAccessible: true).Success
            .Should().BeTrue();
        requests.Should().Contain(arguments =>
            arguments.Contains("user/issue-types") &&
            arguments.Contains("X-GitHub-Api-Version: 2026-03-10"));
        requests.Should().Contain(arguments =>
            arguments.Contains("user/issue-fields") &&
            arguments.Contains("X-GitHub-Api-Version: 2026-03-10"));
        requests.Should().Contain(arguments =>
            arguments.Count > 1 &&
            arguments[1] == "graphql" &&
            arguments.Any(argument => argument.Contains("node(id:$projectId)", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task DiscoverEnvironment_OrganizationOwnedProject_Should_ReturnExactProject()
    {
        var requests = new List<IReadOnlyList<string>>();
        var client = CreateClient((_, _) => Task.FromResult(Page(
            "Organization",
            [("PVT_org", "Certus")],
            false,
            null)), requests);

        var environment = await client.DiscoverEnvironmentAsync("CertusOrg/Certus", "Certus");

        environment.Outcome.Should().Be(ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_org");
        requests.Should().Contain(arguments =>
            arguments.Contains("orgs/CertusOrg/issue-types"));
        requests.Should().Contain(arguments =>
            arguments.Contains("orgs/CertusOrg/issue-fields"));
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

        environment.Outcome.Should().Be(ReadOutcome.Found);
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

        environment.Outcome.Should().Be(ReadOutcome.NotFound);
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

        environment.Outcome.Should().Be(ReadOutcome.Ambiguous);
        environment.Value.Should().BeNull();
    }

    [Fact]
    public async Task DiscoverEnvironment_ProjectAfterFirstPage_Should_ContinueUsingEndCursor()
    {
        var requests = new List<IReadOnlyList<string>>();
        var projectPageCount = 0;
        var client = CreateClient((_, _) =>
            Task.FromResult(++projectPageCount == 1
                ? Page("User", [("PVT_other", "Other")], true, "next-page")
                : Page("User", [("PVT_later", "Certus")], false, null)),
            requests);

        var environment = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        environment.Outcome.Should().Be(ReadOutcome.Found);
        environment.Value!.ProjectId.Should().Be("PVT_later");
        var projectRequests = requests
            .Where(arguments => arguments.Any(argument =>
                argument.StartsWith("query=", StringComparison.Ordinal) &&
                argument.Contains("repositoryOwner", StringComparison.Ordinal)))
            .ToArray();
        projectRequests.Should().HaveCount(2);
        projectRequests[0].Single(argument => argument.StartsWith("query=", StringComparison.Ordinal))
            .Should().Contain("... on User")
            .And.Contain("... on Organization")
            .And.Contain("pageInfo")
            .And.NotContain("$project");
        projectRequests[1].Should().Contain("after=next-page");
        projectRequests.Should().OnlyContain(arguments =>
            arguments.Count >= 2 &&
            arguments[0] == "api" &&
            arguments[1] == "graphql");
        projectRequests.SelectMany(arguments => arguments)
            .Should().NotContain("--method");
        projectRequests.SelectMany(arguments => arguments)
            .Where(argument => argument.StartsWith("query=", StringComparison.Ordinal))
            .Should().OnlyContain(argument => !argument.Contains("mutation", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DiscoverEnvironment_MissingConfiguration_Should_RemainUnavailableAndFailPreflight()
    {
        var client = CreateClient(
            (_, _) => Task.FromResult(Page("User", [("PVT_user", "Certus")], false, null)),
            issueTypesJson: "[]",
            issueFieldsJson: "[]",
            projectFieldsJson: ProjectFields(includeStatus: false));

        var result = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.IssueTypes.Options.Should().BeEmpty();
        result.Value.NativePriority.Field.Availability.Should().Be(AvailabilityState.Unavailable);
        result.Value.Status.Field.Availability.Should().Be(AvailabilityState.Unavailable);
        var preflight = Preflight.Validate(result.Value, authenticated: true, repositoryAccessible: true);
        preflight.Success.Should().BeFalse();
        preflight.Errors.Should().Contain(error => error.Contains("Issue Types"));
        preflight.Errors.Should().Contain(error => error.Contains("Native Priority"));
        preflight.Errors.Should().Contain(error => error.Contains("Project Status"));
    }

    [Fact]
    public async Task DiscoverEnvironment_IssueFieldReadFailure_Should_ReturnApiFailure()
    {
        var client = CreateClient(
            (_, _) => Task.FromResult(Page("User", [("PVT_user", "Certus")], false, null)),
            failIssueFields: true);

        var result = await client.DiscoverEnvironmentAsync("MehdiDolati/Certus", "Certus");

        result.Outcome.Should().Be(ReadOutcome.ApiFailure);
        result.Message.Should().Contain("Issue Fields permission");
    }

    [Fact]
    public async Task GetAuthenticatedIdentityAsync_AcceptedScopesHeader_Should_NotCountAsGranted()
    {
        var client = new GitHubReadClient((_, _) => Task.FromResult(
            "HTTP/2 200\r\nx-oauth-scopes: repo, read:project\r\nX-Accepted-OAuth-Scopes: project\r\n\r\n{\"login\":\"maintainer\"}"));

        var result = await client.GetAuthenticatedIdentityAsync();

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.GrantedOAuthScopes.Should().BeEquivalentTo(["repo", "read:project"]);
    }

    [Theory]
    [InlineData("User", AvailabilityState.Unavailable)]
    [InlineData("Organization", AvailabilityState.Available)]
    public async Task DiscoverReadCapabilitiesAsync_DifferentViewerFromProjectOwner_Should_ValidateNativeFieldOwner(
        string ownerType, AvailabilityState expected)
    {
        var client = new GitHubReadClient((arguments, _) => Task.FromResult(arguments.Contains("user")
            ? "HTTP/2 200\r\nX-OAuth-Scopes: repo, project\r\n\r\n{\"login\":\"maintainer\"}"
            : """
              {"node_id":"R_example","owner":{"login":"owner"},"name":"backlog","has_issues":true,"permissions":{"push":true}}
              """));
        var environment = new GitHubEnvironment
        {
            OwnerLogin = "owner",
            OwnerType = ownerType,
            ProjectId = "PVT_selected",
            ProjectViewerCanUpdate = true
        };

        var result = await client.DiscoverReadCapabilitiesAsync("owner/backlog", environment);

        result.Outcome.Should().Be(ReadOutcome.Found);
        var nativePriority = result.Value!.NativePriorityCapabilities;
        if (expected == AvailabilityState.Unavailable)
        {
            nativePriority.Should().Contain(capability => capability.State == AvailabilityState.Unavailable &&
                capability.Name == "Personal owner native configuration");
        }
        else
        {
            nativePriority.Should().OnlyContain(capability => capability.State == AvailabilityState.Available);
        }
    }

    private static GitHubReadClient CreateClient(
        Func<IReadOnlyList<string>, CancellationToken, Task<string>> projectPage,
        List<IReadOnlyList<string>>? requests = null,
        string? issueTypesJson = null,
        string? issueFieldsJson = null,
        string? projectFieldsJson = null,
        bool failIssueFields = false) =>
        new(async (arguments, cancellationToken) =>
        {
            requests?.Add(arguments);
            if (arguments.Any(argument =>
                argument.EndsWith("issue-types", StringComparison.Ordinal)))
            {
                return issueTypesJson ?? IssueTypes();
            }
            if (arguments.Any(argument =>
                argument.EndsWith("issue-fields", StringComparison.Ordinal)))
            {
                if (failIssueFields)
                {
                    throw new InvalidOperationException("Issue Fields permission is missing.");
                }
                return issueFieldsJson ?? IssueFields();
            }

            var query = arguments.FirstOrDefault(argument =>
                argument.StartsWith("query=", StringComparison.Ordinal));
            if (query?.Contains("repositoryOwner", StringComparison.Ordinal) == true)
            {
                return await projectPage(arguments, cancellationToken);
            }
            if (query?.Contains("node(id:$projectId)", StringComparison.Ordinal) == true)
            {
                return projectFieldsJson ?? ProjectFields();
            }

            throw new InvalidOperationException(
                $"Unexpected mocked gh request: {string.Join(" ", arguments)}");
        });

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

    private static string IssueTypes() =>
        JsonSerializer.Serialize(new[]
        {
            new { node_id = "IT_epic", name = "Epic", is_enabled = true },
            new { node_id = "IT_feature", name = "Feature", is_enabled = true },
            new { node_id = "IT_task", name = "Task", is_enabled = false }
        });

    private static string IssueFields() =>
        JsonSerializer.Serialize(new[]
        {
            new
            {
                id = 42,
                name = "Priority",
                data_type = "single_select",
                options = new[]
                {
                    new { id = 201, name = "Urgent" },
                    new { id = 202, name = "High" },
                    new { id = 203, name = "Medium" },
                    new { id = 204, name = "Low" }
                }
            }
        });

    private static string ProjectFields(bool includeStatus = true)
    {
        object[] nodes = includeStatus
            ? [
                new
                {
                    id = "PVTF_status",
                    name = "Status",
                    options = new[]
                    {
                        new { id = "PVTFO_backlog", name = "Backlog" },
                        new { id = "PVTFO_ready", name = "Ready" },
                        new { id = "PVTFO_progress", name = "In Progress" },
                        new { id = "PVTFO_review", name = "In Review" },
                        new { id = "PVTFO_done", name = "Done" },
                        new { id = "PVTFO_canceled", name = "Canceled" }
                    }
                }
            ]
            : [];
        return JsonSerializer.Serialize(new
        {
            data = new
            {
                node = new
                {
                    fields = new
                    {
                        nodes,
                        pageInfo = new { hasNextPage = false, endCursor = (string?)null }
                    }
                }
            }
        });
    }
}
