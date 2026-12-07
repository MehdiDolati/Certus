namespace Certus.BacklogImporter.Models;

public enum ReadOutcome
{
    Found,
    NotFound,
    Inaccessible,
    Ambiguous,
    ApiFailure
}

public enum AvailabilityState
{
    Available,
    Unavailable,
    Unknown
}

public enum OptionAvailability
{
    Available,
    Disabled,
    Unknown
}

public enum LiveValueState
{
    Set,
    Unset,
    Unreadable,
    Unknown
}

public enum ProjectItemContentType
{
    Issue,
    PullRequest,
    DraftIssue,
    Unknown
}

public sealed record ReadEvidence(string Source, string Observation);

public sealed record ReadResult<T>
    where T : class
{
    private ReadResult(ReadOutcome outcome, T? value, string? message)
    {
        if (outcome == ReadOutcome.Found)
        {
            if (value is null)
            {
                throw new ArgumentException("Found results must contain a value.", nameof(value));
            }
        }
        else if (value is not null)
        {
            throw new ArgumentException("Only Found results may contain a value.", nameof(value));
        }

        Outcome = outcome;
        Value = value;
        Message = message;
    }

    public ReadOutcome Outcome { get; }
    public T? Value { get; }
    public string? Message { get; }
    public bool IsFound => Outcome == ReadOutcome.Found;

    public static ReadResult<T> Found(T value) =>
        value is null
            ? throw new ArgumentNullException(nameof(value))
            : new ReadResult<T>(ReadOutcome.Found, value, null);

    public static ReadResult<T> NotFound(string message) =>
        new ReadResult<T>(ReadOutcome.NotFound, default, message);

    public static ReadResult<T> Inaccessible(string message) =>
        new ReadResult<T>(ReadOutcome.Inaccessible, default, message);

    public static ReadResult<T> Ambiguous(string message) =>
        new ReadResult<T>(ReadOutcome.Ambiguous, default, message);

    public static ReadResult<T> ApiFailure(string message) =>
        new ReadResult<T>(ReadOutcome.ApiFailure, default, message);
}

public sealed record GitHubField
{
    private GitHubField(string? id, string name, AvailabilityState availability)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Field name must not be empty.", nameof(name));
        }
        if (availability == AvailabilityState.Available && string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Available fields require a non-empty ID.", nameof(id));
        }
        if (availability != AvailabilityState.Available && id is not null)
        {
            throw new ArgumentException("Unavailable and Unknown fields must have a null ID.", nameof(id));
        }

        Id = id;
        Name = name;
        Availability = availability;
    }

    public string? Id { get; }
    public string Name { get; }
    public AvailabilityState Availability { get; }

    public static GitHubField Available(string id, string name) =>
        new(id, name, AvailabilityState.Available);

    public static GitHubField Unavailable(string name) =>
        new(null, name, AvailabilityState.Unavailable);

    public static GitHubField Unknown(string name) =>
        new(null, name, AvailabilityState.Unknown);
}

public sealed record GitHubFieldOption
{
    private GitHubFieldOption(
        string id,
        string name,
        OptionAvailability availability,
        IReadOnlyList<ReadEvidence> evidence)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Field option IDs must not be empty.", nameof(id));
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Field option names must not be empty.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(evidence);
        if (availability == OptionAvailability.Available && evidence.Count == 0)
        {
            throw new ArgumentException(
                "Available field options require non-empty evidence.",
                nameof(evidence));
        }

        Id = id;
        Name = name;
        Availability = availability;
        Evidence = evidence;
    }

    public string Id { get; }
    public string Name { get; }
    public OptionAvailability Availability { get; }
    public IReadOnlyList<ReadEvidence> Evidence { get; }

    public static GitHubFieldOption Available(
        string id,
        string name,
        IReadOnlyList<ReadEvidence> evidence) =>
        new(id, name, OptionAvailability.Available, evidence);

    public static GitHubFieldOption Disabled(
        string id,
        string name,
        IReadOnlyList<ReadEvidence> evidence) =>
        new(id, name, OptionAvailability.Disabled, evidence);

    public static GitHubFieldOption Unknown(
        string id,
        string name,
        IReadOnlyList<ReadEvidence> evidence) =>
        new(id, name, OptionAvailability.Unknown, evidence);
}

public sealed record GitHubFieldContext
{
    public GitHubFieldContext(
        GitHubField field,
        IReadOnlyList<GitHubFieldOption> options)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        ArgumentNullException.ThrowIfNull(options);
        Options = options;
    }

    public GitHubField Field { get; }
    public IReadOnlyList<GitHubFieldOption> Options { get; }
}

public sealed record AuthenticatedIdentity(
    string Login,
    IReadOnlyList<ReadEvidence> Evidence,
    IReadOnlySet<string>? GrantedOAuthScopes = null);

public sealed record RepositoryAccess(
    string RepositoryId,
    string Owner,
    string Name,
    IReadOnlyList<ReadEvidence> Evidence,
    bool? CanPush = null,
    bool? HasIssues = null);

public sealed record ProjectItem(
    string ItemId,
    ProjectItemContentType ContentType,
    GitHubIssue? Issue,
    IReadOnlyList<ProjectFieldValue> FieldValues);

public sealed record ProjectFieldValue(
    string FieldId,
    string FieldName,
    AvailabilityState FieldAvailability,
    IReadOnlyList<GitHubFieldOption> SelectedOptions,
    string? UnavailableReason);

public sealed record LiveValue<T>
{
    private LiveValue(
        LiveValueState state,
        T? value,
        IReadOnlyList<ReadEvidence> evidence)
    {
        if (state == LiveValueState.Set)
        {
            if (value is null)
            {
                throw new ArgumentException("Set live values require a non-null value.", nameof(value));
            }
        }
        else if (value is not null)
        {
            throw new ArgumentException(
                "Unset, Unreadable, and Unknown live values require a null value.",
                nameof(value));
        }

        ArgumentNullException.ThrowIfNull(evidence);
        State = state;
        Value = value;
        Evidence = evidence;
    }

    public LiveValueState State { get; }
    public T? Value { get; }
    public IReadOnlyList<ReadEvidence> Evidence { get; }

    public static LiveValue<T> Set(T value, IReadOnlyList<ReadEvidence> evidence) =>
        value is null
            ? throw new ArgumentNullException(nameof(value))
            : new LiveValue<T>(LiveValueState.Set, value, evidence);

    public static LiveValue<T> Unset(IReadOnlyList<ReadEvidence> evidence) =>
        new LiveValue<T>(LiveValueState.Unset, default, evidence);

    public static LiveValue<T> Unreadable(IReadOnlyList<ReadEvidence> evidence) =>
        new LiveValue<T>(LiveValueState.Unreadable, default, evidence);

    public static LiveValue<T> Unknown(IReadOnlyList<ReadEvidence> evidence) =>
        new LiveValue<T>(LiveValueState.Unknown, default, evidence);
}

public sealed record LiveIssueState(
    GitHubIssue Issue,
    LiveValue<GitHubFieldOption> IssueType,
    LiveValue<GitHubFieldOption> NativePriority,
    IReadOnlyList<ReadEvidence> Evidence);

public sealed record IssueProjectState(
    string? ItemId,
    bool IsArchived,
    LiveValue<GitHubFieldOption> Status);

public sealed record ProjectMembership(
    bool IsMember,
    IReadOnlyList<ReadEvidence> Evidence);

public sealed record PermissionCapability(
    string Name,
    AvailabilityState State,
    IReadOnlyList<ReadEvidence> Evidence);

public sealed record GitHubReadCapabilities(
    IReadOnlyList<PermissionCapability> RepositoryCapabilities,
    IReadOnlyList<PermissionCapability> ProjectCapabilities,
    IReadOnlyList<PermissionCapability> IssueTypeCapabilities,
    IReadOnlyList<PermissionCapability> NativePriorityCapabilities,
    IReadOnlyList<PermissionCapability> SubIssueCapabilities,
    IReadOnlyList<ReadEvidence> Evidence);
