using System.Diagnostics;
using System.Text.Json;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class GitHubReadClient : IGitHubReadClient
{
    private readonly Func<IReadOnlyList<string>, CancellationToken, Task<string>> _runGhAsync;

    public GitHubReadClient()
        : this(RunGhAsync)
    {
    }

    internal GitHubReadClient(Func<IReadOnlyList<string>, CancellationToken, Task<string>> runGhAsync)
    {
        _runGhAsync = runGhAsync;
    }

    private async Task<string> GetAuthenticatedIdentityLegacyAsync(CancellationToken cancellationToken)
    {
        var output = await RunGhAsync(["api", "user", "--jq", ".login"], cancellationToken);
        return output.Trim();
    }

    public async Task<ReadResult<AuthenticatedIdentity>> GetAuthenticatedIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var login = await GetAuthenticatedIdentityLegacyAsync(cancellationToken);
            return ReadResult<AuthenticatedIdentity>.Found(
                new AuthenticatedIdentity(
                    login,
                    [new ReadEvidence("gh api user", "Authenticated login returned successfully.")]));
        }
        catch (Exception exception)
        {
            return ReadResult<AuthenticatedIdentity>.Inaccessible(exception.Message);
        }
    }

    public async Task<ReadResult<RepositoryAccess>> GetRepositoryAccessAsync(
        string repository,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await RunGhAsync(["api", $"repos/{repository}"], cancellationToken);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var repositoryId = root.TryGetProperty("node_id", out var id)
                ? id.GetString() ?? string.Empty
                : string.Empty;
            var parts = repository.Split('/', 2);
            return ReadResult<RepositoryAccess>.Found(
                new RepositoryAccess(
                    repositoryId,
                    parts.Length > 0 ? parts[0] : string.Empty,
                    parts.Length > 1 ? parts[1] : string.Empty,
                    [new ReadEvidence("gh api repos/{owner}/{repo}", "Repository metadata returned successfully.")]));
        }
        catch (Exception exception)
        {
            return ReadResult<RepositoryAccess>.Inaccessible(exception.Message);
        }
    }

    public async Task<ReadResult<GitHubIssue>> GetIssueAsync(
        string repository,
        int issueNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var issues = await SearchIssuesAsync(repository, cancellationToken);
            var issue = issues.FirstOrDefault(candidate => candidate.Number == issueNumber);
            return issue is null
                ? ReadResult<GitHubIssue>.NotFound($"Issue #{issueNumber} was not found.")
                : ReadResult<GitHubIssue>.Found(issue);
        }
        catch (Exception exception)
        {
            return ReadResult<GitHubIssue>.ApiFailure(exception.Message);
        }
    }

    public async Task<ReadResult<IReadOnlyList<GitHubIssue>>> SearchIssuesByExactMarkerAsync(
        string repository,
        string exactMarker,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(exactMarker))
        {
            return ReadResult<IReadOnlyList<GitHubIssue>>.ApiFailure(
                "The exact importer marker must not be empty.");
        }

        try
        {
            var issues = await SearchIssuesAsync(repository, cancellationToken);
            var matches = issues
                .Where(issue =>
                    issue.Body?.Contains(exactMarker, StringComparison.Ordinal) == true)
                .ToArray();

            return matches.Length switch
            {
                0 => ReadResult<IReadOnlyList<GitHubIssue>>.NotFound(
                    "No Issue contained the exact importer marker."),
                1 => ReadResult<IReadOnlyList<GitHubIssue>>.Found(matches),
                _ => ReadResult<IReadOnlyList<GitHubIssue>>.Ambiguous(
                    "Multiple Issues contained the exact importer marker.")
            };
        }
        catch (Exception exception)
        {
            return ReadResult<IReadOnlyList<GitHubIssue>>.ApiFailure(exception.Message);
        }
    }

    public async Task<bool> RepositoryExistsAsync(string repository, CancellationToken cancellationToken = default)
    {
        try
        {
            await RunGhAsync(["api", $"repos/{repository}"], cancellationToken);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<GitHubIssue>> SearchIssuesAsync(string repository, CancellationToken cancellationToken = default)
    {
        var json = await RunGhAsync(["api", "--paginate", $"repos/{repository}/issues?state=all&per_page=100"], cancellationToken);
        var issues = JsonSerializer.Deserialize<JsonElement>(json);
        if (issues.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<GitHubIssue>();
        foreach (var issue in issues.EnumerateArray())
        {
            result.Add(new GitHubIssue
            {
                NodeId = issue.TryGetProperty("node_id", out var nodeId) ? nodeId.GetString() ?? string.Empty : string.Empty,
                DatabaseId = issue.TryGetProperty("id", out var databaseId) ? databaseId.GetInt64() : 0,
                RestIssueId = issue.TryGetProperty("id", out var restId) ? restId.GetInt64() : 0,
                Number = issue.TryGetProperty("number", out var number) ? number.GetInt32() : 0,
                Title = issue.TryGetProperty("title", out var title) ? title.GetString() ?? string.Empty : string.Empty,
                Body = issue.TryGetProperty("body", out var body) ? body.GetString() : null
            });
        }
        return result;
    }

    private async Task<GitHubEnvironment?> DiscoverEnvironmentLegacyAsync(
        string repository,
        string project,
        CancellationToken cancellationToken)
    {
        var owner = repository.Split('/', 2)[0];
        var query = $$"""
            query($login:String!,$after:String) {
              repositoryOwner(login:$login) {
                ... on User {
                  projectsV2(first:100,after:$after) {
                    nodes { id title }
                    pageInfo { endCursor hasNextPage }
                  }
                }
                ... on Organization {
                  projectsV2(first:100,after:$after) {
                    nodes { id title }
                    pageInfo { endCursor hasNextPage }
                  }
                }
              }
            }
            """;
        var matches = new List<string>();
        string? cursor = null;
        var hasNextPage = true;
        while (hasNextPage)
        {
            var arguments = new List<string>
            {
                "api",
                "graphql",
                "-f",
                $"query={query}",
                "-f",
                $"login={owner}"
            };
            if (cursor is not null)
            {
                arguments.Add("-f");
                arguments.Add($"after={cursor}");
            }

            var json = await _runGhAsync(arguments, cancellationToken);
            using var document = JsonDocument.Parse(json);
            var data = document.RootElement.GetProperty("data");
            if (!data.TryGetProperty("repositoryOwner", out var repositoryOwner) ||
                repositoryOwner.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            var connection = repositoryOwner.GetProperty("projectsV2");
            foreach (var node in connection.GetProperty("nodes").EnumerateArray())
            {
                if (node.TryGetProperty("title", out var title) &&
                    string.Equals(title.GetString(), project, StringComparison.Ordinal))
                {
                    matches.Add(node.GetProperty("id").GetString()
                        ?? throw new InvalidDataException("A matching Project did not contain an ID."));
                }
            }

            var pageInfo = connection.GetProperty("pageInfo");
            hasNextPage = pageInfo.GetProperty("hasNextPage").GetBoolean();
            cursor = pageInfo.GetProperty("endCursor").ValueKind == JsonValueKind.Null
                ? null
                : pageInfo.GetProperty("endCursor").GetString();
            if (hasNextPage && string.IsNullOrEmpty(cursor))
            {
                throw new InvalidDataException("GitHub indicated another Project page without an end cursor.");
            }
        }

        return matches.Count switch
        {
            0 => null,
            1 => new GitHubEnvironment
            {
                RepositoryId = repository,
                ProjectId = matches[0],
                Status = new GitHubFieldContext(
                    GitHubField.Unknown("Status"),
                    []),
                IssueTypes = new GitHubFieldContext(
                    GitHubField.Unknown("Issue Type"),
                    []),
                NativePriority = new GitHubFieldContext(
                    GitHubField.Unknown("Priority"),
                    [])
            },
            _ => throw new InvalidOperationException($"Multiple Projects named '{project}' were found for owner '{owner}'.")
        };
    }

    public async Task<ReadResult<GitHubEnvironment>> DiscoverEnvironmentAsync(
        string repository,
        string project,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var environment = await DiscoverEnvironmentLegacyAsync(
                repository,
                project,
                cancellationToken);
            return environment is null
                ? ReadResult<GitHubEnvironment>.NotFound(
                    $"GitHub Project '{project}' was not found.")
                : ReadResult<GitHubEnvironment>.Found(environment);
        }
        catch (InvalidOperationException exception)
            when (exception.Message.Contains("Multiple Projects", StringComparison.Ordinal))
        {
            return ReadResult<GitHubEnvironment>.Ambiguous(exception.Message);
        }
        catch (Exception exception)
        {
            return ReadResult<GitHubEnvironment>.ApiFailure(exception.Message);
        }
    }

    public Task<ReadResult<IReadOnlyList<ProjectItem>>> DiscoverProjectItemsAsync(
        string repository,
        string project,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            ReadResult<IReadOnlyList<ProjectItem>>.ApiFailure(
                "Project item discovery is not implemented by T015."));
    }

    public async Task<IReadOnlyList<GitHubIssue>> SearchProjectItemsAsync(string repository, string project, CancellationToken cancellationToken = default) =>
        await SearchIssuesAsync(repository, cancellationToken);

    private async Task<IReadOnlyList<GitHubIssue>> ReadSubIssuesLegacyAsync(
        string repository,
        int parentIssueNumber,
        CancellationToken cancellationToken)
    {
        var json = await RunGhAsync(["api", $"repos/{repository}/issues/{parentIssueNumber}/sub_issues"], cancellationToken);
        using var document = JsonDocument.Parse(json);
        var result = new List<GitHubIssue>();
        foreach (var issue in document.RootElement.EnumerateArray())
        {
            result.Add(new GitHubIssue
            {
                DatabaseId = issue.TryGetProperty("id", out var id) ? id.GetInt64() : 0,
                RestIssueId = issue.TryGetProperty("id", out var restId) ? restId.GetInt64() : 0,
                Number = issue.TryGetProperty("number", out var number) ? number.GetInt32() : 0,
                NodeId = issue.TryGetProperty("node_id", out var nodeId) ? nodeId.GetString() ?? string.Empty : string.Empty,
                Title = issue.TryGetProperty("title", out var title) ? title.GetString() ?? string.Empty : string.Empty,
                Body = issue.TryGetProperty("body", out var body) ? body.GetString() : null
            });
        }
        return result;
    }

    public async Task<ReadResult<IReadOnlyList<GitHubIssue>>> ReadSubIssuesAsync(
        string repository,
        int parentIssueNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var subIssues = await ReadSubIssuesLegacyAsync(
                repository,
                parentIssueNumber,
                cancellationToken);
            return ReadResult<IReadOnlyList<GitHubIssue>>.Found(subIssues);
        }
        catch (Exception exception)
        {
            return ReadResult<IReadOnlyList<GitHubIssue>>.ApiFailure(exception.Message);
        }
    }

    public Task<ReadResult<LiveIssueState>> GetLiveIssueStateAsync(
        string repository,
        int issueNumber,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            ReadResult<LiveIssueState>.ApiFailure(
                "Live Issue state reads are not implemented by T015."));

    public async Task<ReadResult<GitHubReadCapabilities>> DiscoverReadCapabilitiesAsync(
        string repository,
        string project,
        CancellationToken cancellationToken = default)
    {
        var repositoryAccess = await GetRepositoryAccessAsync(repository, cancellationToken);
        if (repositoryAccess.Outcome != ReadOutcome.Found)
        {
            return ReadResult<GitHubReadCapabilities>.ApiFailure(
                repositoryAccess.Message ?? "Repository read capabilities are unavailable.");
        }

        var evidence = new[]
        {
            new ReadEvidence("Repository metadata read", "Repository metadata was read successfully.")
        };
        IReadOnlyList<PermissionCapability> capabilities =
        [
            new PermissionCapability("Repository metadata read", AvailabilityState.Available, evidence)
        ];
        return ReadResult<GitHubReadCapabilities>.Found(
            new GitHubReadCapabilities(
                capabilities,
                [new PermissionCapability("Project read", AvailabilityState.Unknown, evidence)],
                [new PermissionCapability("Issue Types read", AvailabilityState.Unknown, evidence)],
                [new PermissionCapability("Native Priority read", AvailabilityState.Unknown, evidence)],
                [new PermissionCapability("Sub-issues read", AvailabilityState.Unknown, evidence)],
                evidence));
    }

    private static async Task<string> RunGhAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "gh",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start GitHub CLI.");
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
