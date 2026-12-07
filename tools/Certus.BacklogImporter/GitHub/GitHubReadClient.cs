using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class GitHubReadClient : IGitHubReadClient
{
    internal const string GitHubRestApiVersion = "2026-03-10";
    private readonly Func<IReadOnlyList<string>, CancellationToken, Task<string>> _runGhAsync;

    private sealed record DiscoveredProject(string Id, string OwnerType);

    public GitHubReadClient()
        : this(RunGhAsync)
    {
    }

    internal GitHubReadClient(Func<IReadOnlyList<string>, CancellationToken, Task<string>> runGhAsync)
    {
        _runGhAsync = runGhAsync;
    }

    public async Task<ReadResult<AuthenticatedIdentity>> GetAuthenticatedIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _runGhAsync(["api", "--include", "user"], cancellationToken);
            using var reader = new StringReader(response);
            if (reader.ReadLine()?.StartsWith("HTTP/", StringComparison.Ordinal) != true)
            {
                throw new InvalidDataException("GitHub did not return the expected HTTP headers for the identity check.");
            }

            var scopes = new HashSet<string>(StringComparer.Ordinal);
            string? line;
            while (!string.IsNullOrEmpty(line = reader.ReadLine()))
            {
                var separator = line.IndexOf(':');
                if (separator < 1)
                {
                    throw new InvalidDataException("GitHub returned an invalid identity response header.");
                }
                if (line.AsSpan(0, separator).Equals("X-OAuth-Scopes", StringComparison.OrdinalIgnoreCase))
                {
                    scopes.UnionWith(line[(separator + 1)..].Split(',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                }
            }
            if (line is null)
            {
                throw new InvalidDataException("GitHub did not return an identity response body.");
            }

            using var document = JsonDocument.Parse(reader.ReadToEnd());
            var login = ReadRequiredString(document.RootElement, "login");
            return ReadResult<AuthenticatedIdentity>.Found(
                new AuthenticatedIdentity(
                    login,
                    [new ReadEvidence("gh api --include user", "Authenticated login returned successfully.")],
                    scopes.Count == 0 ? null : scopes));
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
            var json = await _runGhAsync(["api", $"repos/{repository}"], cancellationToken);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var repositoryId = ReadRequiredString(root, "node_id");
            var owner = ReadRequiredString(root.GetProperty("owner"), "login");
            var name = ReadRequiredString(root, "name");
            var canPush = root.TryGetProperty("permissions", out var permissions) && permissions.ValueKind != JsonValueKind.Null
                ? ReadOptionalBoolean(permissions, "push")
                : null;
            return ReadResult<RepositoryAccess>.Found(
                new RepositoryAccess(
                    repositoryId, owner, name,
                    [new ReadEvidence("gh api repos/{owner}/{repo}", "Repository metadata returned successfully.")],
                    canPush, ReadOptionalBoolean(root, "has_issues")));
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
            await _runGhAsync(["api", $"repos/{repository}"], cancellationToken);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<GitHubIssue>> SearchIssuesAsync(string repository, CancellationToken cancellationToken = default)
    {
        var json = await _runGhAsync(["api", "--paginate", $"repos/{repository}/issues?state=all&per_page=100"], cancellationToken);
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

    private async Task<DiscoveredProject?> DiscoverProjectLegacyAsync(
        string repository,
        string project,
        CancellationToken cancellationToken)
    {
        var owner = repository.Split('/', 2)[0];
        var query = $$"""
            query($login:String!,$after:String) {
              repositoryOwner(login:$login) {
                __typename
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
            string? ownerType = null;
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
            var data = ReadGraphQlData(document.RootElement);
            if (!data.TryGetProperty("repositoryOwner", out var repositoryOwner) ||
                repositoryOwner.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            var currentOwnerType = repositoryOwner.GetProperty("__typename").GetString()
                ?? throw new InvalidDataException("The Project owner did not include its type.");
            if (ownerType is not null &&
                !string.Equals(ownerType, currentOwnerType, StringComparison.Ordinal))
            {
                throw new InvalidDataException("The Project owner type changed while reading Project pages.");
            }
            ownerType = currentOwnerType;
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
            1 => new DiscoveredProject(
                matches[0],
                ownerType ?? throw new InvalidDataException("The Project owner type was not read.")),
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
            var discoveredProject = await DiscoverProjectLegacyAsync(
                repository,
                project,
                cancellationToken);
            if (discoveredProject is null)
            {
                return ReadResult<GitHubEnvironment>.NotFound(
                    $"GitHub Project '{project}' was not found.");
            }

            var owner = repository.Split('/', 2)[0];
            var ownerPath = discoveredProject.OwnerType switch
            {
                "Organization" => $"orgs/{owner}",
                "User" => "user",
                _ => throw new InvalidDataException(
                    $"Unsupported GitHub Project owner type '{discoveredProject.OwnerType}'.")
            };
            var issueTypesJson = await _runGhAsync(
                [
                    "api",
                    "--header",
                    $"X-GitHub-Api-Version: {GitHubRestApiVersion}",
                    $"{ownerPath}/issue-types"
                ],
                cancellationToken);
            var issueFieldsJson = await _runGhAsync(
                [
                    "api",
                    "--header",
                    $"X-GitHub-Api-Version: {GitHubRestApiVersion}",
                    $"{ownerPath}/issue-fields"
                ],
                cancellationToken);
            var projectConfiguration = await ReadProjectFieldsAsync(
                discoveredProject.Id,
                cancellationToken);

            var evidence = new[]
            {
                new ReadEvidence(
                    $"gh api {ownerPath}/issue-types (API {GitHubRestApiVersion})",
                    "Owner Issue Types were read successfully."),
                new ReadEvidence(
                    $"gh api {ownerPath}/issue-fields (API {GitHubRestApiVersion})",
                    "Owner Issue Fields were read successfully."),
                new ReadEvidence(
                    "GitHub GraphQL ProjectV2.fields",
                    "Project fields and single-select options were read successfully.")
            };
            var issueTypes = ParseIssueTypes(issueTypesJson, evidence.Take(1).ToArray());
            var nativePriority = ParseNativePriority(issueFieldsJson, evidence.Skip(1).Take(1).ToArray());
            var status = ParseProjectStatus(projectConfiguration.Fields, evidence.Skip(2).ToArray());
            return ReadResult<GitHubEnvironment>.Found(new GitHubEnvironment
            {
                RepositoryId = repository,
                ProjectId = discoveredProject.Id,
                OwnerLogin = owner,
                OwnerType = discoveredProject.OwnerType,
                ProjectViewerCanUpdate = projectConfiguration.ViewerCanUpdate,
                Status = status,
                IssueTypes = new GitHubFieldContext(
                    GitHubField.Unknown("Issue Type"),
                    issueTypes),
                NativePriority = nativePriority,
                Evidence = evidence
            });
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

    private async Task<(IReadOnlyList<JsonElement> Fields, bool? ViewerCanUpdate)> ReadProjectFieldsAsync(
        string projectId,
        CancellationToken cancellationToken)
    {
        const string query = """
            query($projectId:ID!,$after:String) {
              node(id:$projectId) {
                ... on ProjectV2 {
                  viewerCanUpdate
                  fields(first:100,after:$after) {
                    nodes {
                      ... on ProjectV2SingleSelectField {
                        id
                        name
                        options { id name }
                      }
                    }
                    pageInfo { endCursor hasNextPage }
                  }
                }
              }
            }
            """;
        var result = new List<JsonElement>();
        bool? viewerCanUpdate = null;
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
                $"projectId={projectId}"
            };
            if (cursor is not null)
            {
                arguments.Add("-f");
                arguments.Add($"after={cursor}");
            }

            var json = await _runGhAsync(arguments, cancellationToken);
            using var document = JsonDocument.Parse(json);
            var data = ReadGraphQlData(document.RootElement);
            if (!data.TryGetProperty("node", out var projectNode) ||
                projectNode.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("GitHub did not return the discovered Project.");
            }
            var pageCanUpdate = ReadOptionalBoolean(projectNode, "viewerCanUpdate");
            if (pageCanUpdate.HasValue && viewerCanUpdate.HasValue && viewerCanUpdate != pageCanUpdate)
            {
                throw new InvalidDataException("Project edit permission changed between field pages.");
            }
            viewerCanUpdate ??= pageCanUpdate;
            var fields = projectNode.GetProperty("fields");
            result.AddRange(fields.GetProperty("nodes").EnumerateArray()
                .Select(field => field.Clone()));

            var pageInfo = fields.GetProperty("pageInfo");
            hasNextPage = pageInfo.GetProperty("hasNextPage").GetBoolean();
            cursor = pageInfo.GetProperty("endCursor").ValueKind == JsonValueKind.Null
                ? null
                : pageInfo.GetProperty("endCursor").GetString();
            if (hasNextPage && string.IsNullOrEmpty(cursor))
            {
                throw new InvalidDataException("GitHub indicated another Project field page without an end cursor.");
            }
        }

        return (result, viewerCanUpdate);
    }

    private static IReadOnlyList<GitHubFieldOption> ParseIssueTypes(
        string json,
        IReadOnlyList<ReadEvidence> evidence)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("GitHub Issue Type response was not an array.");
        }

        return document.RootElement.EnumerateArray()
            .Select(issueType =>
            {
                var id = issueType.GetProperty("node_id").GetString()
                    ?? throw new InvalidDataException("A GitHub Issue Type did not include a node ID.");
                var name = issueType.GetProperty("name").GetString()
                    ?? throw new InvalidDataException("A GitHub Issue Type did not include a name.");
                var enabled = issueType.GetProperty("is_enabled").GetBoolean();
                return enabled
                    ? GitHubFieldOption.Available(id, name, evidence)
                    : GitHubFieldOption.Disabled(id, name, evidence);
            })
            .ToArray();
    }

    private static GitHubFieldContext ParseNativePriority(
        string json,
        IReadOnlyList<ReadEvidence> evidence)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("GitHub Issue Field response was not an array.");
        }

        var matches = document.RootElement.EnumerateArray()
            .Where(field =>
                field.TryGetProperty("name", out var name) &&
                string.Equals(name.GetString(), "Priority", StringComparison.Ordinal))
            .ToArray();
        if (matches.Length > 1)
        {
            throw new InvalidDataException("Multiple owner Issue Fields named 'Priority' were returned.");
        }
        if (matches.Length == 0 ||
            !matches[0].TryGetProperty("data_type", out var dataType) ||
            !string.Equals(dataType.GetString(), "single_select", StringComparison.Ordinal))
        {
            return new GitHubFieldContext(GitHubField.Unavailable("Priority"), []);
        }

        var priority = matches[0];
        var id = priority.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture);
        var options = priority.GetProperty("options").EnumerateArray()
            .Select(option =>
            {
                var optionId = option.GetProperty("id").GetInt64()
                    .ToString(CultureInfo.InvariantCulture);
                var name = option.GetProperty("name").GetString()
                    ?? throw new InvalidDataException("A native Priority option did not include a name.");
                return GitHubFieldOption.Available(optionId, name, evidence);
            })
            .ToArray();
        return new GitHubFieldContext(
            GitHubField.Available(id, "Priority"),
            options);
    }

    private static GitHubFieldContext ParseProjectStatus(
        IReadOnlyList<JsonElement> projectFields,
        IReadOnlyList<ReadEvidence> evidence)
    {
        var matches = projectFields
            .Where(field =>
                field.TryGetProperty("name", out var name) &&
                string.Equals(name.GetString(), "Status", StringComparison.Ordinal))
            .ToArray();
        if (matches.Length > 1)
        {
            throw new InvalidDataException("Multiple single-select Project fields named 'Status' were returned.");
        }
        if (matches.Length == 0)
        {
            return new GitHubFieldContext(GitHubField.Unavailable("Status"), []);
        }

        var status = matches[0];
        var id = status.GetProperty("id").GetString()
            ?? throw new InvalidDataException("The Project Status field did not include an ID.");
        var options = status.GetProperty("options").EnumerateArray()
            .Select(option =>
            {
                var optionId = option.GetProperty("id").GetString()
                    ?? throw new InvalidDataException("A Project Status option did not include an ID.");
                var name = option.GetProperty("name").GetString()
                    ?? throw new InvalidDataException("A Project Status option did not include a name.");
                return GitHubFieldOption.Available(optionId, name, evidence);
            })
            .ToArray();
        return new GitHubFieldContext(
            GitHubField.Available(id, "Status"),
            options);
    }

    public async Task<ReadResult<IssueProjectState>> ReadIssueProjectStateAsync(
        string projectId,
        string issueNodeId,
        string statusFieldId,
        CancellationToken cancellationToken = default)
    {
        const string query = """
            query($projectId:ID!,$issueId:ID!,$after:String) {
              project:node(id:$projectId) {
                ... on ProjectV2 {
                  id
                  statusField:field(name:"Status") { ... on ProjectV2SingleSelectField { id } }
                }
              }
              issue:node(id:$issueId) {
                ... on Issue {
                  id
                  projectItems(first:100,after:$after,includeArchived:true) {
                    nodes {
                      id isArchived project { id }
                      status:fieldValueByName(name:"Status") {
                        ... on ProjectV2ItemFieldSingleSelectValue {
                          optionId name field { ... on ProjectV2SingleSelectField { id } }
                        }
                      }
                    }
                    pageInfo { endCursor hasNextPage }
                  }
                }
              }
            }
            """;
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
            ArgumentException.ThrowIfNullOrWhiteSpace(issueNodeId);
            ArgumentException.ThrowIfNullOrWhiteSpace(statusFieldId);
            IssueProjectState? match = null;
            string? cursor = null;
            var seenCursors = new HashSet<string>(StringComparer.Ordinal);
            do
            {
                var arguments = new List<string>
                {
                    "api", "graphql", "-f", $"query={query}", "-f", $"projectId={projectId}", "-f", $"issueId={issueNodeId}"
                };
                if (cursor is not null)
                {
                    arguments.Add("-f");
                    arguments.Add($"after={cursor}");
                }

                var json = await _runGhAsync(arguments, cancellationToken);
                using var document = JsonDocument.Parse(json);
                var data = ReadGraphQlData(document.RootElement);
                var project = data.GetProperty("project");
                var issue = data.GetProperty("issue");
                if (project.ValueKind != JsonValueKind.Object || issue.ValueKind != JsonValueKind.Object ||
                    ReadRequiredString(project, "id") != projectId || ReadRequiredString(issue, "id") != issueNodeId)
                {
                    return ReadResult<IssueProjectState>.Inaccessible("GitHub did not return the selected Project and Issue.");
                }
                if (!project.TryGetProperty("statusField", out var statusField) ||
                    statusField.ValueKind != JsonValueKind.Object || ReadRequiredString(statusField, "id") != statusFieldId)
                {
                    return ReadResult<IssueProjectState>.ApiFailure("The selected Project no longer returned the configured Status field.");
                }

                var items = issue.GetProperty("projectItems");
                foreach (var item in items.GetProperty("nodes").EnumerateArray())
                {
                    if (ReadRequiredString(item.GetProperty("project"), "id") != projectId)
                    {
                        continue;
                    }
                    if (match is not null)
                    {
                        return ReadResult<IssueProjectState>.Ambiguous("Multiple items for the Issue were returned in the selected Project.");
                    }
                    var itemId = ReadRequiredString(item, "id");
                    var archived = item.GetProperty("isArchived").GetBoolean();
                    match = new IssueProjectState(itemId, archived, archived
                        ? LiveValue<GitHubFieldOption>.Unknown([new ReadEvidence("Project item", "The item is archived.")])
                        : ReadProjectStatusValue(item, statusFieldId));
                }

                var pageInfo = items.GetProperty("pageInfo");
                cursor = pageInfo.GetProperty("hasNextPage").GetBoolean()
                    ? ReadRequiredString(pageInfo, "endCursor")
                    : null;
                if (cursor is not null && !seenCursors.Add(cursor))
                {
                    return ReadResult<IssueProjectState>.ApiFailure("GitHub repeated a Project item page cursor.");
                }
            } while (cursor is not null);

            return ReadResult<IssueProjectState>.Found(match ?? new IssueProjectState(
                null, false, LiveValue<GitHubFieldOption>.Unknown(
                    [new ReadEvidence("Project items", "Issue was absent from the selected Project on all pages.")])));
        }
        catch (Exception exception)
        {
            return ReadResult<IssueProjectState>.ApiFailure(exception.Message);
        }
    }

    private static LiveValue<GitHubFieldOption> ReadProjectStatusValue(JsonElement item, string statusFieldId)
    {
        const string source = "GitHub GraphQL Project Status";
        try
        {
            var status = item.GetProperty("status");
            if (status.ValueKind == JsonValueKind.Null)
            {
                return LiveValue<GitHubFieldOption>.Unset([new ReadEvidence(source, "No Status value was set.")]);
            }
            if (ReadRequiredString(status.GetProperty("field"), "id") != statusFieldId)
            {
                throw new InvalidDataException("GitHub returned a value for a different Status field.");
            }
            ReadEvidence[] evidence = [new(source, "The configured Status value was read successfully.")];
            var option = GitHubFieldOption.Available(
                ReadRequiredString(status, "optionId"), ReadRequiredString(status, "name"), evidence);
            return LiveValue<GitHubFieldOption>.Set(option, evidence);
        }
        catch (Exception exception)
        {
            return LiveValue<GitHubFieldOption>.Unreadable([new ReadEvidence(source, exception.Message)]);
        }
    }

    public async Task<IReadOnlyList<GitHubIssue>> SearchProjectItemsAsync(string repository, string project, CancellationToken cancellationToken = default) =>
        await SearchIssuesAsync(repository, cancellationToken);

    private async Task<IReadOnlyList<GitHubIssue>> ReadSubIssuesLegacyAsync(
        string repository,
        int parentIssueNumber,
        CancellationToken cancellationToken)
    {
        var json = await _runGhAsync(["api", $"repos/{repository}/issues/{parentIssueNumber}/sub_issues"], cancellationToken);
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

    public async Task<ReadResult<LiveIssueState>> GetLiveIssueStateAsync(
        string repository,
        int issueNumber,
        long? nativePriorityFieldId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await _runGhAsync(
                ["api", "--header", $"X-GitHub-Api-Version: {GitHubRestApiVersion}", $"repos/{repository}/issues/{issueNumber}"],
                cancellationToken);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var number = root.GetProperty("number").GetInt32();
            if (number != issueNumber)
            {
                return ReadResult<LiveIssueState>.ApiFailure("GitHub returned a different Issue than requested.");
            }
            var issue = new GitHubIssue
            {
                Number = number,
                NodeId = ReadRequiredString(root, "node_id"),
                DatabaseId = root.GetProperty("id").GetInt64(),
                RestIssueId = root.GetProperty("id").GetInt64(),
                Title = ReadRequiredString(root, "title"),
                Body = root.TryGetProperty("body", out var body) ? body.GetString() : null
            };
            ReadEvidence[] evidence = [new("GitHub REST Issue", "The requested Issue was returned.")];
            var issueType = ReadLiveIssueType(root, evidence);
            var nativePriority = nativePriorityFieldId is long fieldId
                ? await ReadNativePriorityAsync(repository, issueNumber, fieldId, cancellationToken)
                : LiveValue<GitHubFieldOption>.Unknown([]);

            return ReadResult<LiveIssueState>.Found(new LiveIssueState(issue, issueType, nativePriority, evidence));
        }
        catch (Exception exception)
        {
            return ReadResult<LiveIssueState>.ApiFailure(exception.Message);
        }
    }

    private static LiveValue<GitHubFieldOption> ReadLiveIssueType(JsonElement issue, IReadOnlyList<ReadEvidence> evidence)
    {
        if (issue.TryGetProperty("type", out var type))
        {
            if (type.ValueKind == JsonValueKind.Null)
            {
                return LiveValue<GitHubFieldOption>.Unset(evidence);
            }
            if (type.ValueKind == JsonValueKind.Object &&
                type.TryGetProperty("name", out var typeName) && typeName.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(typeName.GetString()))
            {
                var name = typeName.GetString()!;
                return LiveValue<GitHubFieldOption>.Set(GitHubFieldOption.Available(name, name, evidence), evidence);
            }
        }
        return LiveValue<GitHubFieldOption>.Unreadable([new ReadEvidence("GitHub REST Issue", "The Issue Type was not returned in the expected format.")]);
    }

    private async Task<LiveValue<GitHubFieldOption>> ReadNativePriorityAsync(
        string repository, int issueNumber, long fieldId, CancellationToken cancellationToken)
    {
        const string source = "GitHub REST Issue field values";
        try
        {
            var json = await _runGhAsync(
                ["api", "--paginate", "--slurp", "--header", $"X-GitHub-Api-Version: {GitHubRestApiVersion}",
                    $"repos/{repository}/issues/{issueNumber}/issue-field-values?per_page=100"],
                cancellationToken);
            using var document = JsonDocument.Parse(json);
            var pages = document.RootElement;
            if (pages.GetArrayLength() == 0)
            {
                throw new InvalidDataException("GitHub returned no Issue field value pages.");
            }

            ReadEvidence[] evidence = [new(source, "All Issue field value pages were read successfully.")];
            GitHubFieldOption? priority = null;
            foreach (var page in pages.EnumerateArray())
            {
                foreach (var field in page.EnumerateArray())
                {
                    var id = field.GetProperty("issue_field_id").GetInt64();
                    var name = field.TryGetProperty("issue_field_name", out _) ? ReadRequiredString(field, "issue_field_name") : null;
                    var dataType = ReadRequiredString(field, "data_type");
                    var value = field.GetProperty("value");
                    if (id <= 0 || (id == fieldId && name is not (null or "Priority")) || (id != fieldId && name == "Priority"))
                    {
                        throw new InvalidDataException("GitHub returned an invalid or inconsistent Issue field identity.");
                    }
                    if (id != fieldId)
                    {
                        continue;
                    }
                    if (priority is not null || dataType != "single_select")
                    {
                        throw new InvalidDataException("GitHub returned duplicate or incompatible native Priority values.");
                    }
                    var option = field.GetProperty("single_select_option");
                    var optionId = option.GetProperty("id").GetInt64();
                    if (optionId <= 0 || value.GetInt64() != optionId)
                    {
                        throw new InvalidDataException("GitHub returned an inconsistent native Priority selection.");
                    }
                    priority = GitHubFieldOption.Available(
                        optionId.ToString(CultureInfo.InvariantCulture), ReadRequiredString(option, "name"), evidence);
                }
            }

            return priority is null
                ? LiveValue<GitHubFieldOption>.Unset(evidence)
                : LiveValue<GitHubFieldOption>.Set(priority, evidence);
        }
        catch (Exception exception)
        {
            return LiveValue<GitHubFieldOption>.Unreadable([new ReadEvidence(source, exception.Message)]);
        }
    }

    public async Task<ReadResult<GitHubReadCapabilities>> DiscoverReadCapabilitiesAsync(
        string repository,
        GitHubEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        var identity = await GetAuthenticatedIdentityAsync(cancellationToken);
        if (!identity.IsFound)
        {
            return ReadResult<GitHubReadCapabilities>.ApiFailure($"GitHub identity check failed: {identity.Message}");
        }
        var repositoryAccess = await GetRepositoryAccessAsync(repository, cancellationToken);
        if (!repositoryAccess.IsFound)
        {
            return ReadResult<GitHubReadCapabilities>.ApiFailure($"GitHub repository check failed: {repositoryAccess.Message}");
        }

        var viewer = identity.Value!;
        var access = repositoryAccess.Value!;
        if (!string.Equals($"{access.Owner}/{access.Name}", repository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(access.Owner, environment.OwnerLogin, StringComparison.OrdinalIgnoreCase))
        {
            return ReadResult<GitHubReadCapabilities>.ApiFailure("Repository and selected Project owner did not match the requested target.");
        }

        var issues = Permission("Repository Issues are enabled", access.HasIssues, "Repository has_issues",
            "Issues are enabled on the selected repository.", "Issues are disabled on the selected repository.",
            "GitHub did not expose whether Issues are enabled on the selected repository.");
        var push = Permission("Repository push access for native Priority", access.CanPush, "Repository permissions.push",
            "The viewer has repository push access.", "Native Issue field writes require repository push access.",
            "GitHub did not expose the viewer's repository push access.");
        var projectScope = Permission("Project write scope", viewer.GrantedOAuthScopes?.Contains("project"), "X-OAuth-Scopes",
            "The effective credential grants the 'project' scope.",
            "The effective GitHub credential is missing the required 'project' scope; 'read:project' only permits queries.",
            "GitHub did not expose an authoritative list of granted classic OAuth scopes.");
        var projectRole = Permission("Selected Project edit role", environment.ProjectViewerCanUpdate, "ProjectV2.viewerCanUpdate",
            "The viewer can update the selected Project.", "The viewer cannot update the selected Project.",
            "GitHub did not expose whether the viewer can update the selected Project.");

        var nativePriority = new List<PermissionCapability> { push };
        if (environment.OwnerType == "User" &&
            !string.Equals(viewer.Login, environment.OwnerLogin, StringComparison.OrdinalIgnoreCase))
        {
            nativePriority.Add(Permission("Personal owner native configuration", false, "GitHub authenticated identity",
                "Native configuration belongs to the selected owner.",
                "The authenticated login is not the selected personal Project owner; /user native configuration belongs to the authenticated login.",
                "The owner of the native configuration is unverified."));
        }

        return ReadResult<GitHubReadCapabilities>.Found(new GitHubReadCapabilities(
            [issues], [projectScope, projectRole], [], nativePriority, [],
            [.. viewer.Evidence, .. access.Evidence, .. environment.Evidence]));
    }

    private static PermissionCapability Permission(
        string name, bool? available, string source, string allowed, string denied, string unverified) => available switch
    {
        true => new(name, AvailabilityState.Available, [new(source, allowed)]),
        false => new(name, AvailabilityState.Unavailable, [new(source, denied)]),
        null => new(name, AvailabilityState.Unknown, [new(source, unverified)])
    };

    private static string ReadRequiredString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidDataException($"GitHub did not return a valid '{propertyName}' value.");

    private static bool? ReadOptionalBoolean(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetBoolean()
            : null;

    private static JsonElement ReadGraphQlData(JsonElement root)
    {
        if (root.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0)
        {
            var message = string.Join("; ", errors.EnumerateArray().Select(error => ReadRequiredString(error, "message")));
            throw new InvalidDataException($"GitHub GraphQL read failed: {message}");
        }
        return root.GetProperty("data");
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
