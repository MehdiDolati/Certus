using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Certus.BacklogImporter.Import;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class GitHubMutationClient : IGitHubMutationClient
{
    public async Task<GitHubIssue> CreateIssueAsync(string repository, BacklogItem item, string body, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new { title = item.Title, body });
        var json = await RunGhAsync(["api", "--method", "POST", $"repos/{repository}/issues", "--input", "-"], payload, cancellationToken);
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
        RunGhAsync(["api", "--method", "PATCH", $"repos/{repository}/issues/{issueNumber}", "-f", $"body={body}"], null, cancellationToken);

    public Task SetIssueTypeAsync(string repository, GitHubIssue issue, string issueTypeId, CancellationToken cancellationToken = default)
    {
        var query = "mutation($issueId:ID!,$issueTypeId:ID!){updateIssueIssueType(input:{issueId:$issueId,issueTypeId:$issueTypeId}){issue{id}}}";
        return RunGhAsync(["api", "graphql", "-f", $"query={query}", "-f", $"issueId={issue.NodeId}", "-f", $"issueTypeId={issueTypeId}"], null, cancellationToken);
    }

    public Task SetNativePriorityAsync(string repository, int issueNumber, string fieldId, string optionId, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new
        {
            fields = new[] { new { field_id = fieldId, value = new { single_select_option_id = optionId } } }
        });
        return RunGhAsync(["api", "--method", "POST", $"repos/{repository}/issues/{issueNumber}/issue-field-values", "--input", "-"], payload, cancellationToken);
    }

    public async Task<string> AddToProjectAsync(string projectId, GitHubIssue issue, CancellationToken cancellationToken = default)
    {
        var query = "mutation($projectId:ID!,$contentId:ID!){addProjectV2ItemById(input:{projectId:$projectId,contentId:$contentId}){item{id}}}";
        var json = await RunGhAsync(["api", "graphql", "-f", $"query={query}", "-f", $"projectId={projectId}", "-f", $"contentId={issue.NodeId}"], null, cancellationToken);
        using var document = JsonDocument.Parse(json);
        return document.RootElement
            .GetProperty("data")
            .GetProperty("addProjectV2ItemById")
            .GetProperty("item")
            .GetProperty("id")
            .GetString() ?? string.Empty;
    }

    public Task SetProjectStatusAsync(string projectId, string itemId, string statusFieldId, string statusOptionId, CancellationToken cancellationToken = default)
    {
        var query = "mutation($projectId:ID!,$itemId:ID!,$fieldId:ID!,$optionId:String!){updateProjectV2ItemFieldValue(input:{projectId:$projectId,itemId:$itemId,fieldId:$fieldId,value:{singleSelectOptionId:$optionId}}){projectV2Item{id}}}";
        return RunGhAsync(["api", "graphql", "-f", $"query={query}", "-f", $"projectId={projectId}", "-f", $"itemId={itemId}", "-f", $"fieldId={statusFieldId}", "-f", $"optionId={statusOptionId}"], null, cancellationToken);
    }

    public Task AddSubIssueAsync(string repository, int parentIssueNumber, long childDatabaseId, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(new { sub_issue_id = childDatabaseId });
        return RunGhAsync(["api", "--method", "POST", $"repos/{repository}/issues/{parentIssueNumber}/sub_issues", "--input", "-"], payload, cancellationToken);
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
