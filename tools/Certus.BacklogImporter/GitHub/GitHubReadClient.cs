using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class GitHubReadClient : IGitHubReadClient
{
    private const string GitHubRestApiVersion = "2026-03-10";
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
            var data = document.RootElement.GetProperty("data");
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
            var projectFields = await ReadProjectFieldsAsync(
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
            var status = ParseProjectStatus(projectFields, evidence.Skip(2).ToArray());
            return ReadResult<GitHubEnvironment>.Found(new GitHubEnvironment
            {
                RepositoryId = repository,
                ProjectId = discoveredProject.Id,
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

    private async Task<IReadOnlyList<JsonElement>> ReadProjectFieldsAsync(
        string projectId,
        CancellationToken cancellationToken)
    {
        const string query = """
            query($projectId:ID!,$after:String) {
              node(id:$projectId) {
                ... on ProjectV2 {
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
            var data = document.RootElement.GetProperty("data");
            if (!data.TryGetProperty("node", out var projectNode) ||
                projectNode.ValueKind == JsonValueKind.Null)
            {
                throw new InvalidDataException("GitHub did not return the discovered Project.");
            }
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

        return result;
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

    public async Task<ReadResult<IReadOnlyList<ProjectItem>>> DiscoverProjectItemsAsync(
        string repository,
        string project,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var owner = repository.Split('/', 2)[0];
            var query = """
                query($login:String!,$project:String!,$after:String) {
                  repositoryOwner(login:$login) {
                    ... on User { projectsV2(first:100,after:$after) { nodes { id title items(first:100) { nodes { id content { ... on Issue { number title body } } fieldValues(first:100) { nodes { ... on ProjectV2ItemFieldSingleSelectValue { field { ... on ProjectV2FieldCommon { id name } } name } } } } } } } }
                    ... on Organization { projectsV2(first:100,after:$after) { nodes { id title items(first:100) { nodes { id content { ... on Issue { number title body } } fieldValues(first:100) { nodes { ... on ProjectV2ItemFieldSingleSelectValue { field { ... on ProjectV2FieldCommon { id name } } name } } } } } } } }
                  }
                }
                """;
            var json = await RunGhAsync(
                ["api", "graphql", "-f", $"query={query}", "-f", $"login={owner}", "-f", $"project={project}"],
                cancellationToken);
            using var document = JsonDocument.Parse(json);
            var ownerNode = document.RootElement.GetProperty("data").GetProperty("repositoryOwner");
            var projectNodes = ownerNode.GetProperty("projectsV2").GetProperty("nodes").EnumerateArray();
            var matched = projectNodes
                .Where(node => node.TryGetProperty("title", out var title) &&
                               string.Equals(title.GetString(), project, StringComparison.Ordinal))
                .ToArray();
            if (matched.Length != 1)
            {
                return matched.Length == 0
                    ? ReadResult<IReadOnlyList<ProjectItem>>.NotFound($"Project '{project}' was not found.")
                    : ReadResult<IReadOnlyList<ProjectItem>>.Ambiguous($"Multiple Projects named '{project}' were found.");
            }

            var items = new List<ProjectItem>();
            foreach (var node in matched[0].GetProperty("items").GetProperty("nodes").EnumerateArray())
            {
                if (!node.TryGetProperty("content", out var content) ||
                    content.ValueKind != JsonValueKind.Object ||
                    !content.TryGetProperty("number", out var numberNode))
                {
                    continue;
                }
                var issueNumber = numberNode.GetInt32();
                var issue = new GitHubIssue
                {
                    Number = issueNumber,
                    Title = content.TryGetProperty("title", out var titleNode) ? titleNode.GetString() ?? string.Empty : string.Empty,
                    Body = content.TryGetProperty("body", out var bodyNode) ? bodyNode.GetString() : null
                };
                var fields = new List<ProjectFieldValue>();
                if (node.TryGetProperty("fieldValues", out var fieldValues))
                {
                    foreach (var fieldValue in fieldValues.GetProperty("nodes").EnumerateArray())
                    {
                        if (!fieldValue.TryGetProperty("field", out var field) ||
                            !field.TryGetProperty("name", out var fieldNameNode))
                        {
                            continue;
                        }
                        var fieldName = fieldNameNode.GetString() ?? string.Empty;
                        var selected = new List<GitHubFieldOption>();
                        if (fieldValue.TryGetProperty("name", out var optionNameNode) &&
                            !string.IsNullOrWhiteSpace(optionNameNode.GetString()))
                        {
                            var evidence = new[] { new ReadEvidence("Project item field value", "Live Project field value returned.") };
                            selected.Add(GitHubFieldOption.Available(
                                optionNameNode.GetString()!,
                                optionNameNode.GetString()!,
                                evidence));
                        }
                        var fieldId = field.TryGetProperty("id", out var fieldIdNode)
                            ? fieldIdNode.GetString() ?? string.Empty
                            : string.Empty;
                        fields.Add(new ProjectFieldValue(
                            fieldId,
                            fieldName,
                            AvailabilityState.Available,
                            selected,
                            null));
                    }
                }
                items.Add(new ProjectItem(
                    node.TryGetProperty("id", out var itemId) ? itemId.GetString() ?? string.Empty : string.Empty,
                    ProjectItemContentType.Issue,
                    issue,
                    fields));
            }
            return ReadResult<IReadOnlyList<ProjectItem>>.Found(items);
        }
        catch (Exception exception)
        {
            return ReadResult<IReadOnlyList<ProjectItem>>.ApiFailure(exception.Message);
        }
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

    public async Task<ReadResult<LiveIssueState>> GetLiveIssueStateAsync(
        string repository,
        int issueNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var issueResult = await GetIssueAsync(repository, issueNumber, cancellationToken);
            if (!issueResult.IsFound)
            {
                return ReadResult<LiveIssueState>.NotFound(
                    $"Issue #{issueNumber} could not be read.");
            }

            var issue = issueResult.Value!;
            var evidence = new[]
            {
                    new ReadEvidence(
                        "gh api repos/{owner}/{repo}/issues/{issue_number}",
                        "Live REST Issue state was returned.")
                };

            var json = await RunGhAsync(
                ["api", $"repos/{repository}/issues/{issueNumber}"],
                cancellationToken);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            LiveValue<GitHubFieldOption> issueType;
            if (root.TryGetProperty("issue_type", out var issueTypeNode) &&
                issueTypeNode.ValueKind == JsonValueKind.Object &&
                issueTypeNode.TryGetProperty("name", out var issueTypeName) &&
                !string.IsNullOrWhiteSpace(issueTypeName.GetString()))
            {
                var name = issueTypeName.GetString()!;
                issueType = LiveValue<GitHubFieldOption>.Set(
                    GitHubFieldOption.Available(name, name, evidence),
                    evidence);
            }
            else
            {
                issueType = LiveValue<GitHubFieldOption>.Unset(evidence);
            }

            LiveValue<GitHubFieldOption> nativePriority;
            try
            {
                var fieldJson = await RunGhAsync(
                    ["api", $"repos/{repository}/issues/{issueNumber}/issue-field-values"],
                    cancellationToken);
                using var fieldDocument = JsonDocument.Parse(fieldJson);
                var priorityValue = fieldDocument.RootElement.EnumerateArray()
                    .FirstOrDefault(field =>
                        field.TryGetProperty("field_name", out var fieldName) &&
                        string.Equals(fieldName.GetString(), "Priority", StringComparison.Ordinal));
                if (priorityValue.ValueKind == JsonValueKind.Object &&
                    priorityValue.TryGetProperty("value", out var priorityOption) &&
                    priorityOption.TryGetProperty("name", out var priorityName) &&
                    !string.IsNullOrWhiteSpace(priorityName.GetString()))
                {
                    var name = priorityName.GetString()!;
                    nativePriority = LiveValue<GitHubFieldOption>.Set(
                        GitHubFieldOption.Available(name, name, evidence),
                        evidence);
                }
                else
                {
                    nativePriority = LiveValue<GitHubFieldOption>.Unset(evidence);
                }
            }
            catch
            {
                nativePriority = LiveValue<GitHubFieldOption>.Unreadable(evidence);
            }

            LiveValue<GitHubFieldOption> projectStatus;
            LiveValue<ProjectMembership> projectMembership;
            var projectItems = await DiscoverProjectItemsAsync(repository, "Certus", cancellationToken);
            if (!projectItems.IsFound)
            {
                projectStatus = LiveValue<GitHubFieldOption>.Unknown(evidence);
                projectMembership = LiveValue<ProjectMembership>.Unknown(evidence);
            }
            else
            {
                var projectItem = projectItems.Value!.FirstOrDefault(candidate =>
                    candidate.Issue?.Number == issueNumber);
                if (projectItem is null)
                {
                    projectStatus = LiveValue<GitHubFieldOption>.Unset(evidence);
                    projectMembership = LiveValue<ProjectMembership>.Set(
                        new ProjectMembership(false, evidence),
                        evidence);
                }
                else
                {
                    projectMembership = LiveValue<ProjectMembership>.Set(
                        new ProjectMembership(true, evidence),
                        evidence);
                    var statusValue = projectItem.FieldValues
                        .FirstOrDefault(field => string.Equals(field.FieldName, "Status", StringComparison.Ordinal))
                        ?.SelectedOptions.FirstOrDefault();
                    projectStatus = statusValue is null
                        ? LiveValue<GitHubFieldOption>.Unset(evidence)
                        : LiveValue<GitHubFieldOption>.Set(statusValue, evidence);
                }
            }

            return ReadResult<LiveIssueState>.Found(
                new LiveIssueState(
                    issue,
                    issueType,
                    nativePriority,
                    projectStatus,
                    projectMembership,
                    evidence));
        }
        catch (Exception exception)
        {
            return ReadResult<LiveIssueState>.ApiFailure(exception.Message);
        }
    }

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
