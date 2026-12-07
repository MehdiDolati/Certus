namespace Certus.BacklogImporter.Models;

public enum BacklogItemType
{
    Unknown,
    Epic,
    Feature
}

public enum ImportClassification
{
    CREATE,
    ALREADY_IMPORTED,
    RESUME,
    SKIPPED,
    CONFLICT,
    INVALID
}

public enum OperationState
{
    Pending,
    Completed,
    Failed,
    Conflict
}

public sealed class GitHubMapping
{
    public int? IssueNumber { get; set; }
    public bool IssueNumberInvalid { get; set; }
}

public sealed class BacklogItem
{
    public string Id { get; set; } = string.Empty;
    public BacklogItemType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Priority { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Parent { get; set; }
    public string[] Dependencies { get; set; } = [];
    public string[] Source { get; set; } = [];
    public GitHubMapping GitHub { get; set; } = new();
}

public sealed class BacklogDocument
{
    public int SchemaVersion { get; set; }
    public string Product { get; set; } = string.Empty;
    public BacklogItem[] Items { get; set; } = [];
}

public sealed class GitHubIssue
{
    public string NodeId { get; set; } = string.Empty;
    public long DatabaseId { get; set; }
    public long RestIssueId { get; set; }
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public string? IssueTypeId { get; set; }
    public Dictionary<string, string> IssueFieldValues { get; set; } = new(StringComparer.Ordinal);
}

public sealed class GitHubEnvironment
{
    public string RepositoryId { get; set; } = string.Empty;
    public string ProjectId { get; set; } = string.Empty;
    public string? OwnerLogin { get; set; }
    public string? OwnerType { get; set; }
    public bool? ProjectViewerCanUpdate { get; set; }
    public GitHubFieldContext Status { get; set; } =
        new(GitHubField.Unavailable("Status"), []);
    public GitHubFieldContext IssueTypes { get; set; } =
        new(GitHubField.Unavailable("Issue Type"), []);
    public GitHubFieldContext NativePriority { get; set; } =
        new(GitHubField.Unavailable("Priority"), []);
    public IReadOnlyList<ReadEvidence> Evidence { get; set; } = [];
}

public sealed class ImporterOperationMetadata
{
    public OperationState IssueCreated { get; set; } = OperationState.Pending;
    public OperationState IssueType { get; set; } = OperationState.Pending;
    public OperationState NativePriority { get; set; } = OperationState.Pending;
    public OperationState ProjectMembership { get; set; } = OperationState.Pending;
    public OperationState ProjectStatus { get; set; } = OperationState.Pending;
    public OperationState ParentRelationship { get; set; } = OperationState.Pending;
}

public sealed class ImportPlanItem
{
    public required BacklogItem Item { get; init; }
    public ImportClassification Classification { get; set; }
    public GitHubIssue? ExistingIssue { get; set; }
    public string? IssueUrl { get; set; }
    public bool IssueCreatedThisRun { get; set; }
    public bool YamlMappingPersistedThisRun { get; set; }
    public ImporterOperationMetadata Operations { get; set; } = new();
    public string? FailureCause { get; set; }
}
