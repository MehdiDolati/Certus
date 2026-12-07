using System.Text.Json;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.GitHub;

public class RecoveryReadTests
{
    private const string Priority = """
        {"issue_field_id":42,"issue_field_name":"Priority","data_type":"single_select","value":202,
         "single_select_option":{"id":202,"name":"High"}}
        """;
    private const string Unrelated = """
        {"issue_field_id":55,"issue_field_name":"Category","data_type":"text","value":"Alpha"}
        """;

    [Theory]
    [InlineData("[[" + Unrelated + "],[" + Priority + "]]", LiveValueState.Set)]
    [InlineData("[[],[]]", LiveValueState.Unset)]
    [InlineData("[[" + Unrelated + "]]", LiveValueState.Unset)]
    [InlineData("[]", LiveValueState.Unreadable)]
    [InlineData("[[" + Priority + "],{}]", LiveValueState.Unreadable)]
    [InlineData("[[" + Priority + "],[" + Priority + "]]", LiveValueState.Unreadable)]
    [InlineData("[[{\"field_name\":\"Priority\",\"value\":{\"name\":\"High\"}}]]", LiveValueState.Unreadable)]
    [InlineData("[[{\"issue_field_id\":55,\"issue_field_name\":\"Priority\",\"data_type\":\"text\",\"value\":\"High\"}]]", LiveValueState.Unreadable)]
    [InlineData("[[{\"issue_field_id\":42,\"data_type\":\"single_select\",\"value\":202}]]", LiveValueState.Unreadable)]
    public async Task GetLiveIssueStateAsync_PriorityPages_Should_RequireCompleteDocumentedResponse(
        string pages, LiveValueState expected)
    {
        var client = PriorityClient(_ => Task.FromResult(pages));

        var result = await client.GetLiveIssueStateAsync("example/backlog", 42, 42);

        result.Outcome.Should().Be(ReadOutcome.Found);
        var priority = result.Value!.NativePriority;
        priority.State.Should().Be(expected);
        if (expected == LiveValueState.Set)
        {
            priority.Value!.Name.Should().Be("High");
            priority.Value.Id.Should().Be("202");
        }
        else if (expected == LiveValueState.Unreadable)
        {
            priority.Evidence.Should().NotBeEmpty();
        }
    }

    [Theory]
    [InlineData(",\"type\":{\"name\":\"Epic\"}", LiveValueState.Set)]
    [InlineData(",\"type\":null", LiveValueState.Unset)]
    [InlineData("", LiveValueState.Unreadable)]
    public async Task GetLiveIssueStateAsync_IssueTypeResponse_Should_NotInferUnsetFromMissingProperty(
        string typeProperty, LiveValueState expected)
    {
        var client = new GitHubReadClient((arguments, _) =>
        {
            arguments.Should().Contain("repos/example/backlog/issues/42");
            return Task.FromResult($$"""{"id":9,"number":42,"node_id":"I_42","title":"Example"{{typeProperty}}}""");
        });

        var result = await client.GetLiveIssueStateAsync("example/backlog", 42, null);

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.IssueType.State.Should().Be(expected);
        result.Value.NativePriority.State.Should().Be(LiveValueState.Unknown);
    }

    [Fact]
    public async Task GetLiveIssueStateAsync_PriorityReadFails_Should_KeepDiagnostic()
    {
        var client = PriorityClient(_ => throw new InvalidOperationException("Issue Fields permission denied."));

        var result = await client.GetLiveIssueStateAsync("example/backlog", 42, 42);

        result.Value!.NativePriority.State.Should().Be(LiveValueState.Unreadable);
        result.Value.NativePriority.Evidence.Should().Contain(evidence =>
            evidence.Observation.Contains("permission denied", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReadIssueProjectStateAsync_ItemOnLaterPage_Should_UseOnlySelectedProjectAndIssueIds()
    {
        var requests = new List<IReadOnlyList<string>>();
        var client = new GitHubReadClient((arguments, _) =>
        {
            requests.Add(arguments);
            return Task.FromResult(requests.Count == 1
                ? ProjectPage([ProjectItem("PVT_other", "PVTI_other", "PVTFO_elsewhere")], "next-page")
                : ProjectPage([ProjectItem("PVT_target", "PVTI_target", "PVTFO_backlog")]));
        });

        var result = await client.ReadIssueProjectStateAsync("PVT_target", "I_42", "PVTF_status");

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.ItemId.Should().Be("PVTI_target");
        result.Value.Status.Value!.Id.Should().Be("PVTFO_backlog");
        requests.Should().HaveCount(2);
        requests.Should().OnlyContain(arguments => arguments.Contains("projectId=PVT_target") && arguments.Contains("issueId=I_42"));
        requests[0].Single(argument => argument.StartsWith("query=", StringComparison.Ordinal))
            .Should().Contain("node(id:$projectId)").And.Contain("node(id:$issueId)").And.Contain("includeArchived:true");
        requests[1].Should().Contain("after=next-page");
    }

    [Fact]
    public async Task ReadIssueProjectStateAsync_CompleteReadWithoutMatch_Should_ProveNonMembershipOnly()
    {
        var client = new GitHubReadClient((_, _) => Task.FromResult(ProjectPage([])));

        var result = await client.ReadIssueProjectStateAsync("PVT_target", "I_42", "PVTF_status");

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.ItemId.Should().BeNull();
        result.Value.Status.State.Should().Be(LiveValueState.Unknown);
    }

    [Fact]
    public async Task ReadIssueProjectStateAsync_ArchivedMatch_Should_NotMistakeItForAbsence()
    {
        var client = new GitHubReadClient((_, _) => Task.FromResult(ProjectPage(
            [ProjectItem("PVT_target", "PVTI_archived", optionId: null, archived: true)])));

        var result = await client.ReadIssueProjectStateAsync("PVT_target", "I_42", "PVTF_status");

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.ItemId.Should().Be("PVTI_archived");
        result.Value.IsArchived.Should().BeTrue();
    }

    [Fact]
    public async Task ReadIssueProjectStateAsync_PartialGraphQlError_Should_RetainCause()
    {
        var client = new GitHubReadClient((_, _) => Task.FromResult(ProjectPage([], error: "Project items are inaccessible.")));

        var result = await client.ReadIssueProjectStateAsync("PVT_target", "I_42", "PVTF_status");

        result.Outcome.Should().Be(ReadOutcome.ApiFailure);
        result.Message.Should().Contain("inaccessible");
    }

    [Fact]
    public async Task ReadIssueProjectStateAsync_StatusFromDifferentField_Should_KeepMembershipButNotInferUnset()
    {
        var client = new GitHubReadClient((_, _) => Task.FromResult(ProjectPage(
            [ProjectItem("PVT_target", "PVTI_target", "PVTFO_backlog", statusFieldId: "PVTF_other")])));

        var result = await client.ReadIssueProjectStateAsync("PVT_target", "I_42", "PVTF_status");

        result.Outcome.Should().Be(ReadOutcome.Found);
        result.Value!.ItemId.Should().Be("PVTI_target");
        result.Value.Status.State.Should().Be(LiveValueState.Unreadable);
    }

    [Fact]
    public async Task ReadIssueProjectStateAsync_RepeatedCursor_Should_NotProveAbsence()
    {
        var client = new GitHubReadClient((_, _) => Task.FromResult(ProjectPage([], "loop")));

        var result = await client.ReadIssueProjectStateAsync("PVT_target", "I_42", "PVTF_status");

        result.Outcome.Should().Be(ReadOutcome.ApiFailure);
        result.Message.Should().Contain("cursor");
    }

    private static GitHubReadClient PriorityClient(Func<IReadOnlyList<string>, Task<string>> readPriority) =>
        new((arguments, _) =>
        {
            if (arguments.Contains("repos/example/backlog/issues/42"))
            {
                return Task.FromResult("""{"id":9,"number":42,"node_id":"I_42","title":"Example","type":null}""");
            }
            arguments.Should().Contain("repos/example/backlog/issues/42/issue-field-values?per_page=100")
                .And.Contain("--paginate").And.Contain("--slurp").And.Contain("X-GitHub-Api-Version: 2026-03-10");
            return readPriority(arguments);
        });

    private static object ProjectItem(
        string projectId, string itemId, string? optionId, bool archived = false, string statusFieldId = "PVTF_status") => new
    {
        id = itemId,
        isArchived = archived,
        project = new { id = projectId },
        status = optionId is null ? null : new { optionId, name = "Backlog", field = new { id = statusFieldId } }
    };

    private static string ProjectPage(object[] nodes, string? cursor = null, string? error = null) =>
        JsonSerializer.Serialize(new
        {
            data = new
            {
                project = new { id = "PVT_target", statusField = new { id = "PVTF_status" } },
                issue = new
                {
                    id = "I_42",
                    projectItems = new { nodes, pageInfo = new { hasNextPage = cursor is not null, endCursor = cursor } }
                }
            },
            errors = error is null ? Array.Empty<object>() : [new { message = error }]
        });
}
