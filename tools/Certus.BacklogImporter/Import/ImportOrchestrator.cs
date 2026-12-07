using System.Globalization;
using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.Validation;
using Certus.BacklogImporter.YAML;

namespace Certus.BacklogImporter.Import;

public sealed class ImportOrchestrator
{
    private const string ProjectMembershipOperation = "Project membership";
    private const string ProjectStatusOperation = "Project Status";
    private readonly IGitHubReadClient _readClient;
    private readonly IGitHubMutationClient _mutationClient;
    private readonly IBacklogWriter _writer;

    public ImportOrchestrator(
        IGitHubReadClient readClient,
        IGitHubMutationClient mutationClient,
        IBacklogWriter writer)
    {
        _readClient = readClient;
        _mutationClient = mutationClient;
        _writer = writer;
    }

    public async Task<ImportReport> ApplyAsync(
        string backlogPath,
        string repository,
        string project,
        BacklogDocument document,
        CancellationToken cancellationToken = default)
    {
        var environmentResult = await _readClient.DiscoverEnvironmentAsync(repository, project, cancellationToken);
        if (!environmentResult.IsFound)
        {
            throw new InvalidOperationException($"GitHub Project preflight failed: {DescribeReadFailure(environmentResult)}");
        }
        return await ApplyAsync(backlogPath, repository, environmentResult.Value!, document, cancellationToken);
    }

    internal async Task<ImportReport> ApplyAsync(
        string backlogPath,
        string repository,
        GitHubEnvironment environment,
        BacklogDocument document,
        CancellationToken cancellationToken = default)
    {
        var report = new ImportReport();
        var epicsFirst = document.Items.OrderBy(item => item.Type != BacklogItemType.Epic);
        var availableEpics = new Dictionary<string, GitHubIssue>(StringComparer.Ordinal);

        foreach (var item in epicsFirst)
        {
            var itemErrors = BacklogValidator.ValidateItem(document, item);
            ImportPlanItem result;
            GitHubIssue? parent = null;
            if (itemErrors.Count > 0)
            {
                result = new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.INVALID,
                    FailureCause = string.Join("; ", itemErrors)
                };
            }
            else if (item.Type == BacklogItemType.Feature && item.Parent is not null &&
                     !availableEpics.TryGetValue(item.Parent, out parent))
            {
                result = new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.SKIPPED,
                    FailureCause = $"Required parent Epic '{item.Parent}' is unavailable."
                };
            }
            else
            {
                result = await ApplyItemAsync(backlogPath, repository, environment, item, parent, cancellationToken);
            }

            report.Items.Add(result);
            if (item.Type == BacklogItemType.Epic && result.ExistingIssue is { } epic &&
                result.Classification is (ImportClassification.CREATE or ImportClassification.RESUME or ImportClassification.ALREADY_IMPORTED))
            {
                availableEpics[item.Id] = epic;
            }
        }
        return report;
    }

    private async Task<ImportPlanItem> ApplyItemAsync(
        string backlogPath,
        string repository,
        GitHubEnvironment environment,
        BacklogItem item,
        GitHubIssue? parent,
        CancellationToken cancellationToken)
    {
        var result = new ImportPlanItem { Item = item };
        var metadata = result.Operations;
        string? checkpointBody = null;
        var operation = "Issue discovery";

        try
        {
            var exact = await BacklogDiscovery.ResolveAsync(_readClient, repository, item, cancellationToken);
            if (!exact.IsFound && exact.Outcome != ReadOutcome.NotFound)
            {
                return Conflict(DescribeReadFailure(exact));
            }

            var isNew = !exact.IsFound;
            GitHubIssue issue;
            if (isNew)
            {
                operation = "Issue creation";
                var body = IssueMapper.MapBody(item);
                issue = await _mutationClient.CreateIssueAsync(repository, item, body, cancellationToken);
                result.IssueCreatedThisRun = true;
                checkpointBody = string.IsNullOrEmpty(issue.Body) ? body : issue.Body;
            }
            else
            {
                issue = exact.Value!;
                checkpointBody = issue.Body;
            }
            result.ExistingIssue = issue;
            result.IssueUrl = $"https://github.com/{repository}/issues/{issue.Number}";

            if (!isNew)
            {
                operation = "Importer metadata check";
                var parsed = ImporterMetadata.TryParse(issue.Body);
                if (!parsed.IsValid)
                {
                    return Conflict("Importer metadata is missing, malformed, duplicate, or ambiguous.");
                }
                metadata = result.Operations = parsed.Metadata!;
            }

            var needsCreationCheckpoint = metadata.IssueCreated != OperationState.Completed;
            metadata.IssueCreated = OperationState.Completed;
            if (item.GitHub.IssueNumber is null)
            {
                operation = "YAML Issue-number persistence";
                _writer.ReplaceIssueNumber(backlogPath, item.Id, issue.Number);
                result.YamlMappingPersistedThisRun = true;
            }
            if (needsCreationCheckpoint)
            {
                await CheckpointAsync(issue, "Issue creation");
            }

            if (metadata.IssueType != OperationState.Completed &&
                FindAvailableOption(environment.IssueTypes, item.Type.ToString()) is { } issueType)
            {
                operation = "Issue Type";
                var read = await _readClient.GetLiveIssueStateAsync(repository, issue.Number, null, cancellationToken);
                if (!read.IsFound)
                {
                    metadata.IssueType = OperationState.Conflict;
                    return Conflict(DescribeReadFailure(read));
                }
                var live = read.Value!.IssueType;
                var recovery = OperationRecovery.Resolve(metadata.IssueType, Matches(live, issueType.Name), live.State == LiveValueState.Unset);
                if (recovery.State == OperationState.Conflict)
                {
                    metadata.IssueType = OperationState.Conflict;
                    return Conflict(DescribeLiveConflict(live, issueType.Name));
                }
                if (recovery.ShouldRetry)
                {
                    await _mutationClient.SetIssueTypeAsync(repository, issue, issueType.Id, cancellationToken);
                }
                metadata.IssueType = OperationState.Completed;
                await CheckpointAsync(issue, operation);
            }

            if (metadata.NativePriority != OperationState.Completed)
            {
                operation = "Native Priority";
                if (item.Priority is { } intendedPriority)
                {
                    var priority = FindAvailableOption(environment.NativePriority, intendedPriority);
                    if (priority is null || !long.TryParse(environment.NativePriority.Field.Id, NumberStyles.None,
                            CultureInfo.InvariantCulture, out var priorityFieldId) || priorityFieldId <= 0)
                    {
                        metadata.NativePriority = OperationState.Conflict;
                        return Conflict("The configured Priority option is unavailable or the field ID is not a positive integer.");
                    }
                    var shouldSet = isNew;
                    if (!isNew)
                    {
                        var read = await _readClient.GetLiveIssueStateAsync(repository, issue.Number, priorityFieldId, cancellationToken);
                        if (!read.IsFound)
                        {
                            metadata.NativePriority = OperationState.Conflict;
                            return Conflict(DescribeReadFailure(read));
                        }
                        var live = read.Value!.NativePriority;
                        var recovery = OperationRecovery.Resolve(metadata.NativePriority, Matches(live, priority.Name), live.State == LiveValueState.Unset);
                        if (recovery.State == OperationState.Conflict)
                        {
                            metadata.NativePriority = OperationState.Conflict;
                            return Conflict(DescribeLiveConflict(live, priority.Name));
                        }
                        shouldSet = recovery.ShouldRetry;
                    }
                    if (shouldSet)
                    {
                        await _mutationClient.SetNativePriorityAsync(repository, issue.Number, priorityFieldId, priority.Name, cancellationToken);
                    }
                }
                metadata.NativePriority = OperationState.Completed;
                await CheckpointAsync(issue, operation);
            }

            if (await ApplyProjectAsync(issue, isNew) is { } projectConflict)
            {
                return projectConflict;
            }

            if (parent is not null && metadata.ParentRelationship != OperationState.Completed)
            {
                operation = "Parent relationship";
                var shouldAdd = isNew;
                if (!isNew)
                {
                    var subIssues = await _readClient.ReadSubIssuesAsync(repository, parent.Number, cancellationToken);
                    if (!subIssues.IsFound)
                    {
                        metadata.ParentRelationship = OperationState.Conflict;
                        return Conflict(DescribeReadFailure(subIssues));
                    }
                    shouldAdd = subIssues.Value!.All(child => child.Number != issue.Number);
                }
                if (shouldAdd)
                {
                    await _mutationClient.AddSubIssueAsync(repository, parent.Number, issue.DatabaseId, cancellationToken);
                }
                metadata.ParentRelationship = OperationState.Completed;
                await CheckpointAsync(issue, operation);
            }

            result.Classification = isNew ? ImportClassification.CREATE : ImportClassification.RESUME;
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return Conflict(ex.Message);
        }

        ImportPlanItem Conflict(string cause)
        {
            result.Classification = ImportClassification.CONFLICT;
            result.FailureCause = $"{operation} failed: {cause}";
            return result;
        }

        async Task CheckpointAsync(GitHubIssue issue, string checkpointOperation)
        {
            operation = $"{checkpointOperation} metadata checkpoint";
            var updatedBody = ImporterMetadata.Update(checkpointBody, metadata);
            if (!string.Equals(checkpointBody, updatedBody, StringComparison.Ordinal))
            {
                await _mutationClient.UpdateIssueBodyAsync(repository, issue.Number, updatedBody, cancellationToken);
                checkpointBody = updatedBody;
            }
        }

        async Task<ImportPlanItem?> ApplyProjectAsync(GitHubIssue issue, bool isNew)
        {
            var membershipPending = metadata.ProjectMembership != OperationState.Completed;
            var statusPending = metadata.ProjectStatus != OperationState.Completed;
            if (!membershipPending && !statusPending)
            {
                return null;
            }

            operation = membershipPending ? ProjectMembershipOperation : ProjectStatusOperation;
            if (string.IsNullOrWhiteSpace(environment.ProjectId))
            {
                return ProjectConflict("The selected Project ID is missing.");
            }
            var statusFieldId = environment.Status.Field.Id;
            var statusOption = FindAvailableOption(environment.Status, item.Status);
            if (statusFieldId is null || (statusPending && statusOption is null))
            {
                if (statusPending)
                {
                    operation = ProjectStatusOperation;
                }
                return ProjectConflict($"The selected Project's Status field or its '{item.Status}' option is unavailable.");
            }

            IssueProjectState? live = null;
            if (!isNew)
            {
                var read = await _readClient.ReadIssueProjectStateAsync(environment.ProjectId, issue.NodeId, statusFieldId, cancellationToken);
                if (!read.IsFound)
                {
                    return ProjectConflict(DescribeReadFailure(read));
                }
                live = read.Value!;
                if (live.IsArchived)
                {
                    return ProjectConflict("The selected Project item is archived; leaving it unchanged.");
                }
                if (live.ItemId is null && (!membershipPending || !statusPending))
                {
                    return ProjectConflict("The Issue is no longer on the selected Project despite a completed membership or Status checkpoint; leaving it unchanged.");
                }
                if (live.ItemId is not null && string.IsNullOrWhiteSpace(live.ItemId))
                {
                    return ProjectConflict("The selected Project returned an unreadable item ID.");
                }
            }

            var itemId = live?.ItemId;
            if (itemId is null)
            {
                operation = ProjectMembershipOperation;
                itemId = await _mutationClient.AddToProjectAsync(environment.ProjectId, issue, cancellationToken);
                if (string.IsNullOrWhiteSpace(itemId))
                {
                    return ProjectConflict("The Project add did not return an item ID.");
                }
                metadata.ProjectMembership = OperationState.Completed;
                await CheckpointAsync(issue, ProjectMembershipOperation);

                if (!isNew)
                {
                    // A resumed add may assign a default Status or return an existing membership.
                    operation = ProjectStatusOperation;
                    var read = await _readClient.ReadIssueProjectStateAsync(environment.ProjectId, issue.NodeId, statusFieldId, cancellationToken);
                    if (!read.IsFound)
                    {
                        return ProjectConflict(DescribeReadFailure(read));
                    }
                    live = read.Value!;
                    if (live.IsArchived || live.ItemId != itemId)
                    {
                        return ProjectConflict("The added Project item could not be verified as the same active membership; leaving Status unchanged.");
                    }
                }
            }

            if (statusPending && !isNew && live!.Status.State != LiveValueState.Unset && !Matches(live.Status, item.Status))
            {
                operation = ProjectStatusOperation;
                return ProjectConflict(DescribeLiveConflict(live.Status, item.Status));
            }
            if (metadata.ProjectMembership != OperationState.Completed)
            {
                metadata.ProjectMembership = OperationState.Completed;
                await CheckpointAsync(issue, ProjectMembershipOperation);
            }
            if (statusPending)
            {
                operation = ProjectStatusOperation;
                if (isNew || live!.Status.State == LiveValueState.Unset)
                {
                    await _mutationClient.SetProjectStatusAsync(environment.ProjectId, itemId, statusFieldId, statusOption!.Id, cancellationToken);
                }
                metadata.ProjectStatus = OperationState.Completed;
                await CheckpointAsync(issue, ProjectStatusOperation);
            }
            return null;
        }

        ImportPlanItem ProjectConflict(string cause)
        {
            if (operation == ProjectMembershipOperation)
            {
                metadata.ProjectMembership = OperationState.Conflict;
            }
            else
            {
                metadata.ProjectStatus = OperationState.Conflict;
            }
            return Conflict(cause);
        }
    }

    private static GitHubFieldOption? FindAvailableOption(GitHubFieldContext context, string name) =>
        context.Options.FirstOrDefault(option => option.Name == name && option.Availability == OptionAvailability.Available);

    private static bool Matches(LiveValue<GitHubFieldOption> live, string name) =>
        live.State == LiveValueState.Set && live.Value!.Name == name;

    private static string DescribeLiveConflict(LiveValue<GitHubFieldOption> live, string intended)
    {
        if (live.State == LiveValueState.Set)
        {
            return $"Live value is '{live.Value!.Name}', not '{intended}'; leaving it unchanged.";
        }
        var evidence = string.Join("; ", live.Evidence.Select(entry => $"{entry.Source}: {entry.Observation}"));
        var state = $"Live value is {live.State.ToString().ToLowerInvariant()}.";
        return evidence.Length == 0 ? state : $"{state} {evidence}";
    }

    private static string DescribeReadFailure<T>(ReadResult<T> read) where T : class =>
        read.Message ?? $"GitHub returned {read.Outcome}.";
}
