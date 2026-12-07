using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Certus.BacklogImporter.Import;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class GitHubMutationClient : IGitHubMutationClient
{
    private readonly Func<IReadOnlyList<string>, string?, CancellationToken, Task<string>> _runGhAsync;

    public GitHubMutationClient() : this(RunGhAsync)
    {
    }

    internal GitHubMutationClient(Func<IReadOnlyList<string>, string?, CancellationToken, Task<string>> runGhAsync)
    {
        _runGhAsync = runGhAsync;
    }

    public async Task<GitHubIssue> CreateIssueAsync(string repository, BacklogItem item, string body, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new { title = item.Title, body });
        var json = await _runGhAsync(["api", "--method", "POST", $"repos/{repository}/issues", "--input", "-"], payload, cancellationToken);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return new GitHubIssue
        {
            NodeId = root.GetProperty("node_id").GetString() ?? string.Empty,
            DatabaseId = root.GetProperty("id").GetInt64(),
            RestIssueId = root.GetProperty("id").GetInt64(),
            Number = root.GetProperty("number").GetInt32(),
            Title = root.GetProperty("title").GetString() ?? string.Empty,
            Body = root.TryGetProperty("body", out var bodyNode) ? bodyNode.GetString() : body
        };
    }

    public Task UpdateIssueBodyAsync(string repository, int issueNumber, string body, CancellationToken cancellationToken = default) =>
        _runGhAsync(["api", "--method", "PATCH", $"repos/{repository}/issues/{issueNumber}", "-f", $"body={body}"], null, cancellationToken);

    public Task SetIssueTypeAsync(string repository, GitHubIssue issue, string issueTypeId, CancellationToken cancellationToken = default)
    {
        var query = "mutation($issueId:ID!,$issueTypeId:ID!){updateIssueIssueType(input:{issueId:$issueId,issueTypeId:$issueTypeId}){issue{id}}}";
        return _runGhAsync(["api", "graphql", "-f", $"query={query}", "-f", $"issueId={issue.NodeId}", "-f", $"issueTypeId={issueTypeId}"], null, cancellationToken);
    }

    public Task SetNativePriorityAsync(string repository, int issueNumber, long fieldId, string optionName, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fieldId);
        ArgumentException.ThrowIfNullOrWhiteSpace(optionName);

        var payload = JsonSerializer.Serialize(new
        {
            issue_field_values = new[] { new { field_id = fieldId, value = optionName } }
        });
        return _runGhAsync(
            [
                "api", "--method", "POST", $"repos/{repository}/issues/{issueNumber}/issue-field-values",
                "--header", $"X-GitHub-Api-Version: {GitHubReadClient.GitHubRestApiVersion}", "--input", "-"
            ],
            payload,
            cancellationToken);
    }

    public async Task<string> AddToProjectAsync(string projectId, GitHubIssue issue, CancellationToken cancellationToken = default)
    {
        var query = "mutation($projectId:ID!,$contentId:ID!){addProjectV2ItemById(input:{projectId:$projectId,contentId:$contentId}){item{id}}}";
        var json = await _runGhAsync(["api", "graphql", "-f", $"query={query}", "-f", $"projectId={projectId}", "-f", $"contentId={issue.NodeId}"], null, cancellationToken);
        return ReadProjectMutationItemId(json, "addProjectV2ItemById", "item");
    }

    public async Task SetProjectStatusAsync(string projectId, string itemId, string statusFieldId, string statusOptionId, CancellationToken cancellationToken = default)
    {
        var query = "mutation($projectId:ID!,$itemId:ID!,$fieldId:ID!,$optionId:String!){updateProjectV2ItemFieldValue(input:{projectId:$projectId,itemId:$itemId,fieldId:$fieldId,value:{singleSelectOptionId:$optionId}}){projectV2Item{id}}}";
        var json = await _runGhAsync(["api", "graphql", "-f", $"query={query}", "-f", $"projectId={projectId}", "-f", $"itemId={itemId}", "-f", $"fieldId={statusFieldId}", "-f", $"optionId={statusOptionId}"], null, cancellationToken);
        ReadProjectMutationItemId(json, "updateProjectV2ItemFieldValue", "projectV2Item");
    }

    public Task AddSubIssueAsync(string repository, int parentIssueNumber, long childDatabaseId, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new { sub_issue_id = childDatabaseId });
        return _runGhAsync(["api", "--method", "POST", $"repos/{repository}/issues/{parentIssueNumber}/sub_issues", "--input", "-"], payload, cancellationToken);
    }

    private static string ReadProjectMutationItemId(string json, string mutation, string itemProperty)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("errors", out var errors) &&
                (errors.ValueKind != JsonValueKind.Array || errors.GetArrayLength() > 0))
            {
                throw new InvalidOperationException($"GitHub GraphQL {mutation} returned errors: {errors.GetRawText()}");
            }

            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty(mutation, out var result) && result.ValueKind == JsonValueKind.Object &&
                result.TryGetProperty(itemProperty, out var item) && item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String &&
                id.GetString() is { } itemId && !string.IsNullOrWhiteSpace(itemId))
            {
                return itemId;
            }
        }

        throw new InvalidOperationException($"GitHub GraphQL {mutation} did not return a Project item ID.");
    }

    private static async Task<string> RunGhAsync(IReadOnlyList<string> arguments, string? input, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "gh",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = input is not null,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start GitHub CLI.");
        if (input is not null)
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"gh api failed ({process.ExitCode}): {stderr}");
        }
        return stdout;
    }
}
