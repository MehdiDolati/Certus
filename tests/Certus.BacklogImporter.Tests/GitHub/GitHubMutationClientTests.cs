using System.Globalization;
using System.Text.Json;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.GitHub;

public class GitHubMutationClientTests
{
    [Fact]
    public async Task SetPriority_DiscoveredOption_Should_PostVersionedNumericFieldIdAndOptionName()
    {
        const string repository = "owner/repo";
        const int issueNumber = 17;
        const long fieldId = 5_000_000_123;
        using var cancellation = new CancellationTokenSource();
        var requests = new List<(IReadOnlyList<string> Arguments, string? Input, CancellationToken Token)>();
        var client = new GitHubMutationClient((arguments, input, token) =>
        {
            requests.Add((arguments.ToArray(), input, token));
            return Task.FromResult("{}");
        });
        var operations = new NativeFieldOperations(client);

        await operations.SetPriorityAsync(
            repository,
            PriorityEnvironment(fieldId.ToString(CultureInfo.InvariantCulture)),
            new GitHubIssue { Number = issueNumber },
            new BacklogItem { Priority = "High" },
            cancellation.Token);

        var request = Assert.Single(requests);
        request.Arguments.Should().Equal(
            "api", "--method", "POST", $"repos/{repository}/issues/{issueNumber}/issue-field-values",
            "--header", "X-GitHub-Api-Version: 2026-03-10", "--input", "-");
        request.Token.Should().Be(cancellation.Token);
        request.Input.Should().NotBeNull();
        using var document = JsonDocument.Parse(request.Input!);
        var envelope = Assert.Single(document.RootElement.EnumerateObject());
        envelope.Name.Should().Be("issue_field_values");
        var field = Assert.Single(envelope.Value.EnumerateArray());
        field.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo(new[] { "field_id", "value" });
        field.GetProperty("field_id").GetInt64().Should().Be(fieldId);
        field.GetProperty("value").GetString().Should().Be("High");
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task SetNativePriority_NonpositiveFieldId_Should_RejectBeforeCallingGh(long fieldId)
    {
        var client = new GitHubMutationClient(UnexpectedRequest);

        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.SetNativePriorityAsync("owner/repo", 17, fieldId, "High"));

        exception.ParamName.Should().Be("fieldId");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task SetNativePriority_BlankOptionName_Should_RejectBeforeCallingGh(string? optionName)
    {
        var client = new GitHubMutationClient(UnexpectedRequest);

        var exception = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            client.SetNativePriorityAsync("owner/repo", 17, 123L, optionName!));

        exception.ParamName.Should().Be("optionName");
    }

    [Theory]
    [InlineData("field-id")]
    [InlineData("0")]
    [InlineData("9223372036854775808")]
    public async Task SetPriority_InvalidDiscoveredId_Should_RejectBeforeCallingGh(string fieldId)
    {
        var operations = new NativeFieldOperations(new GitHubMutationClient(UnexpectedRequest));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => operations.SetPriorityAsync(
            "owner/repo", PriorityEnvironment(fieldId), new GitHubIssue { Number = 17 }, new BacklogItem { Priority = "High" }));

        exception.Message.Should().Contain("Priority field ID").And.Contain("positive integer");
    }

    [Fact]
    public async Task AddToProject_ConfirmedItemId_Should_ReturnId()
    {
        var client = WithResponse("""{"data":{"addProjectV2ItemById":{"item":{"id":"PVTI_1"}}}}""");

        var itemId = await client.AddToProjectAsync("PVT_1", new GitHubIssue { NodeId = "I_1" });

        itemId.Should().Be("PVTI_1");
    }

    [Theory]
    [InlineData("""{"data":{"addProjectV2ItemById":{"item":{"id":null}}}}""")]
    [InlineData("""{"data":{"addProjectV2ItemById":{"item":{"id":" "}}}}""")]
    public async Task AddToProject_BlankItemId_Should_RejectResponse(string response)
    {
        var client = WithResponse(response);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.AddToProjectAsync("PVT_1", new GitHubIssue { NodeId = "I_1" }));

        exception.Message.Should().Contain("addProjectV2ItemById").And.Contain("Project item ID");
    }

    [Fact]
    public async Task AddToProject_PartialDataWithGraphQlErrors_Should_ReportError()
    {
        var client = WithResponse("""
            {"data":{"addProjectV2ItemById":{"item":{"id":"PVTI_1"}}},"errors":[{"message":"Requires project scope"}]}
            """);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.AddToProjectAsync("PVT_1", new GitHubIssue { NodeId = "I_1" }));

        exception.Message.Should().Contain("addProjectV2ItemById").And.Contain("Requires project scope");
    }

    [Fact]
    public async Task SetProjectStatus_ConfirmedItemId_Should_Complete()
    {
        var client = WithResponse("""{"data":{"updateProjectV2ItemFieldValue":{"projectV2Item":{"id":"PVTI_1"}}}}""");

        await client.SetProjectStatusAsync("PVT_1", "PVTI_1", "PVTF_status", "backlog");
    }

    [Theory]
    [InlineData("""{"data":{"updateProjectV2ItemFieldValue":{"projectV2Item":null}}}""")]
    [InlineData("""{"data":{"updateProjectV2ItemFieldValue":{"projectV2Item":{"id":""}}}}""")]
    public async Task SetProjectStatus_MissingItemId_Should_RejectResponse(string response)
    {
        var client = WithResponse(response);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.SetProjectStatusAsync("PVT_1", "PVTI_1", "PVTF_status", "backlog"));

        exception.Message.Should().Contain("updateProjectV2ItemFieldValue").And.Contain("Project item ID");
    }

    [Fact]
    public async Task SetProjectStatus_PartialDataWithGraphQlErrors_Should_ReportError()
    {
        var client = WithResponse("""
            {"data":{"updateProjectV2ItemFieldValue":{"projectV2Item":{"id":"PVTI_1"}}},"errors":[{"message":"Status update denied"}]}
            """);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.SetProjectStatusAsync("PVT_1", "PVTI_1", "PVTF_status", "backlog"));

        exception.Message.Should().Contain("updateProjectV2ItemFieldValue").And.Contain("Status update denied");
    }

    private static GitHubEnvironment PriorityEnvironment(string fieldId) => new()
    {
        NativePriority = new GitHubFieldContext(
            GitHubField.Available(fieldId, "Priority"),
            [GitHubFieldOption.Available("202", "High", [new ReadEvidence("fake", "Option discovered.")])])
    };

    private static GitHubMutationClient WithResponse(string response) =>
        new((_, _, _) => Task.FromResult(response));

    private static Task<string> UnexpectedRequest(IReadOnlyList<string> arguments, string? input, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The transport should not be called.");
}
