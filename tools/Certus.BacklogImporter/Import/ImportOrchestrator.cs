using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.Validation;
using Certus.BacklogImporter.YAML;

namespace Certus.BacklogImporter.Import;

public sealed class ImportOrchestrator
{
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
        var report = new ImportReport();
        var environmentResult = await _readClient.DiscoverEnvironmentAsync(repository, project, cancellationToken);
        if (!environmentResult.IsFound)
        {
            throw new InvalidOperationException("GitHub Project preflight failed.");
        }
        var environment = environmentResult.Value!;
        var epicsFirst = document.Items
            .OrderBy(item => item.Type == BacklogItemType.Epic ? 0 : 1)
            .ThenBy(item => Array.IndexOf(document.Items, item));
        var parentStates = new Dictionary<string, ImportClassification>(StringComparer.Ordinal);

        foreach (var item in epicsFirst)
        {
            var itemErrors = BacklogValidator.ValidateItem(document, item);
            if (itemErrors.Count > 0)
            {
                var invalid = new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.INVALID,
                    FailureCause = string.Join("; ", itemErrors)
                };
                report.Items.Add(invalid);
                if (item.Type == BacklogItemType.Epic)
                {
                    parentStates[item.Id] = ImportClassification.INVALID;
                }
                continue;
            }

            if (item.Type == BacklogItemType.Feature &&
                item.Parent is not null &&
                parentStates.TryGetValue(item.Parent, out var parentState) &&
                parentState is ImportClassification.INVALID or ImportClassification.CONFLICT)
            {
                report.Items.Add(new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.SKIPPED,
                    FailureCause = $"Required parent Epic '{item.Parent}' is unavailable."
                });
                continue;
            }

            var exactResult = await BacklogDiscovery.ResolveAsync(
                _readClient,
                repository,
                item,
                cancellationToken);

            if (exactResult.Outcome == ReadOutcome.Ambiguous)
            {
                report.Items.Add(new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.CONFLICT,
                    FailureCause = exactResult.Message ?? "Ambiguous exact identity."
                });
                if (item.Type == BacklogItemType.Epic)
                {
                    parentStates[item.Id] = ImportClassification.CONFLICT;
                }
                continue;
            }
            if (exactResult.Outcome is ReadOutcome.Inaccessible or ReadOutcome.ApiFailure)
            {
                report.Items.Add(new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.CONFLICT,
                    FailureCause = exactResult.Message ?? "GitHub Issue discovery failed."
                });
                if (item.Type == BacklogItemType.Epic)
                {
                    parentStates[item.Id] = ImportClassification.CONFLICT;
                }
                continue;
            }

            var exact = exactResult.Outcome == ReadOutcome.Found
                ? exactResult.Value
                : null;

            try
            {
                GitHubIssue issue;
                ImporterOperationMetadata metadata;
                if (exact is not null)
                {
                    issue = exact;
                    var metadataResult = ImporterMetadata.TryParse(issue.Body);
                    if (!metadataResult.IsValid)
                    {
                        report.Items.Add(new ImportPlanItem
                        {
                            Item = item,
                            ExistingIssue = issue,
                            Classification = ImportClassification.CONFLICT,
                            FailureCause = "Importer metadata is missing, malformed, duplicate, or ambiguous."
                        });
                        if (item.Type == BacklogItemType.Epic)
                        {
                            parentStates[item.Id] = ImportClassification.CONFLICT;
                        }
                        continue;
                    }
                    metadata = metadataResult.Metadata!;
                    metadata.IssueCreated = OperationState.Completed;
                }
                else
                {
                    metadata = new ImporterOperationMetadata();
                    issue = await _mutationClient.CreateIssueAsync(repository, item, IssueMapper.MapBody(item), cancellationToken);
                    metadata.IssueCreated = OperationState.Completed;
                }

                if (item.GitHub.IssueNumber is null)
                {
                    try
                    {
                        _writer.ReplaceIssueNumber(backlogPath, item.Id, issue.Number);
                    }
                    catch (Exception persistenceException)
                    {
                        var outcome = exact is null ? "created" : "rediscovered";
                        var issueUrl = $"https://github.com/{repository}/issues/{issue.Number}";
                        report.Items.Add(new ImportPlanItem
                        {
                            Item = item,
                            ExistingIssue = issue,
                            Classification = ImportClassification.CONFLICT,
                            FailureCause = $"Issue #{issue.Number} was {outcome}, but YAML Issue-number persistence failed: {persistenceException.Message} ({issueUrl})"
                        });
                        if (item.Type == BacklogItemType.Epic)
                        {
                            parentStates[item.Id] = ImportClassification.CONFLICT;
                        }
                        continue;
                    }
                }

                if (exact is null)
                {
                    await _mutationClient.UpdateIssueBodyAsync(
                        repository,
                        issue.Number,
                        ImporterMetadata.Update(issue.Body, metadata),
                        cancellationToken);
                }

                var issueType = environment.IssueTypes.Options.FirstOrDefault(option =>
                    option.Name == item.Type.ToString() &&
                    option.Availability == OptionAvailability.Available);
                if (metadata.IssueType != OperationState.Completed &&
                    issueType is not null)
                {
                    var liveType = await _readClient.GetLiveIssueStateAsync(repository, issue.Number, cancellationToken);
                    var liveMatches = liveType.IsFound &&
                                      liveType.Value!.IssueType.State == LiveValueState.Set &&
                                      liveType.Value.IssueType.Value?.Name == item.Type.ToString();
                    var liveEmpty = liveType.IsFound &&
                                    liveType.Value!.IssueType.State == LiveValueState.Unset;
                    var recovery = OperationRecovery.Resolve(
                        metadata.IssueType,
                        liveMatches,
                        liveEmpty);
                    if (recovery.ShouldRetry)
                    {
                        await _mutationClient.SetIssueTypeAsync(repository, issue, issueType.Id, cancellationToken);
                        metadata.IssueType = OperationState.Completed;
                        await _mutationClient.UpdateIssueBodyAsync(
                            repository,
                            issue.Number,
                            ImporterMetadata.Update(issue.Body, metadata),
                            cancellationToken);
                    }
                    else if (recovery.State == OperationState.Conflict)
                    {
                        metadata.IssueType = OperationState.Conflict;
                    }
                    else
                    {
                        metadata.IssueType = OperationState.Completed;
                    }
                }

                var priority = item.Priority is null
                    ? null
                    : environment.NativePriority.Options.FirstOrDefault(option =>
                        option.Name == item.Priority &&
                        option.Availability == OptionAvailability.Available);
                if (item.Priority is not null &&
                    metadata.NativePriority != OperationState.Completed &&
                    environment.NativePriority.Field.Availability == AvailabilityState.Available &&
                    priority is not null)
                {
                    if (exact is null)
                    {
                        await _mutationClient.SetNativePriorityAsync(
                            repository,
                            issue.Number,
                            environment.NativePriority.Field.Id!,
                            priority.Id,
                            cancellationToken);
                        metadata.NativePriority = OperationState.Completed;
                    }
                    else
                    {
                        var livePriority = await _readClient.GetLiveIssueStateAsync(repository, issue.Number, cancellationToken);
                        if (!livePriority.IsFound ||
                            livePriority.Value!.NativePriority.State == LiveValueState.Unreadable)
                        {
                            metadata.NativePriority = OperationState.Conflict;
                        }
                        else
                        {
                            var liveMatches = livePriority.Value.NativePriority.State == LiveValueState.Set &&
                                              livePriority.Value.NativePriority.Value?.Name == item.Priority;
                            var liveEmpty = livePriority.Value.NativePriority.State == LiveValueState.Unset;
                            var recovery = OperationRecovery.Resolve(metadata.NativePriority, liveMatches, liveEmpty);
                            if (recovery.ShouldRetry)
                            {
                                await _mutationClient.SetNativePriorityAsync(
                                    repository,
                                    issue.Number,
                                    environment.NativePriority.Field.Id!,
                                    priority.Id,
                                    cancellationToken);
                                metadata.NativePriority = OperationState.Completed;
                                await _mutationClient.UpdateIssueBodyAsync(
                                    repository,
                                    issue.Number,
                                    ImporterMetadata.Update(issue.Body, metadata),
                                    cancellationToken);
                            }
                            else
                            {
                                metadata.NativePriority = recovery.State;
                            }
                        }
                    }
                }
                else if (item.Priority is null)
                {
                    metadata.NativePriority = OperationState.Completed;
                }

                await _mutationClient.UpdateIssueBodyAsync(
                    repository,
                    issue.Number,
                    ImporterMetadata.Update(issue.Body, metadata),
                    cancellationToken);

                var projectOperations = new ProjectOperations(_mutationClient);
                if (exact is null &&
                    (metadata.ProjectMembership != OperationState.Completed ||
                     metadata.ProjectStatus != OperationState.Completed))
                {
                    await projectOperations.AddAndSetStatusAsync(environment, issue, item.Status, cancellationToken);
                    metadata.ProjectMembership = OperationState.Completed;
                    metadata.ProjectStatus = OperationState.Completed;
                }
                else if (exact is not null)
                {
                    var liveProject = await _readClient.GetLiveIssueStateAsync(
                        repository,
                        issue.Number,
                        cancellationToken);
                    if (!liveProject.IsFound)
                    {
                        metadata.ProjectMembership = OperationState.Conflict;
                        metadata.ProjectStatus = OperationState.Conflict;
                    }
                    else
                    {
                        var membership = liveProject.Value!.ProjectMembership;
                        if (metadata.ProjectMembership != OperationState.Completed)
                        {
                            if (membership.State == LiveValueState.Set &&
                                membership.Value?.IsMember == true)
                            {
                                metadata.ProjectMembership = OperationState.Completed;
                            }
                            else if (membership.State == LiveValueState.Set)
                            {
                                await projectOperations.AddAndSetStatusAsync(
                                    environment,
                                    issue,
                                    item.Status,
                                    cancellationToken);
                                metadata.ProjectMembership = OperationState.Completed;
                            }
                            else
                            {
                                metadata.ProjectMembership = OperationState.Conflict;
                            }
                        }

                        var status = liveProject.Value.ProjectStatus;
                        if (metadata.ProjectStatus != OperationState.Completed)
                        {
                            if (status.State == LiveValueState.Set &&
                                status.Value?.Name == item.Status)
                            {
                                metadata.ProjectStatus = OperationState.Completed;
                            }
                            else if (status.State == LiveValueState.Unset)
                            {
                                await projectOperations.AddAndSetStatusAsync(
                                    environment,
                                    issue,
                                    item.Status,
                                    cancellationToken);
                                metadata.ProjectStatus = OperationState.Completed;
                            }
                            else
                            {
                                metadata.ProjectStatus = OperationState.Conflict;
                            }
                        }
                    }
                }
                await _mutationClient.UpdateIssueBodyAsync(
                    repository,
                    issue.Number,
                    ImporterMetadata.Update(issue.Body, metadata),
                    cancellationToken);

                if (item.Type == BacklogItemType.Feature &&
                    item.Parent is not null)
                {
                    var parent = report.Items.FirstOrDefault(candidate =>
                        candidate.Item.Id == item.Parent &&
                        candidate.ExistingIssue is not null);
                    if (metadata.ParentRelationship != OperationState.Completed &&
                        parent?.ExistingIssue is not null)
                    {
                        if (exact is null)
                        {
                            await _mutationClient.AddSubIssueAsync(
                                repository,
                                parent.ExistingIssue.Number,
                                issue.DatabaseId,
                                cancellationToken);
                            metadata.ParentRelationship = OperationState.Completed;
                            await _mutationClient.UpdateIssueBodyAsync(
                                repository,
                                issue.Number,
                                ImporterMetadata.Update(issue.Body, metadata),
                                cancellationToken);
                        }
                        else
                        {
                            var subIssues = await _readClient.ReadSubIssuesAsync(
                                repository,
                                parent.ExistingIssue.Number,
                                cancellationToken);
                            if (subIssues.IsFound)
                            {
                                if (subIssues.Value!.Any(child => child.Number == issue.Number))
                                {
                                    metadata.ParentRelationship = OperationState.Completed;
                                }
                                else
                                {
                                    await _mutationClient.AddSubIssueAsync(
                                        repository,
                                        parent.ExistingIssue.Number,
                                        issue.DatabaseId,
                                        cancellationToken);
                                    metadata.ParentRelationship = OperationState.Completed;
                                }
                            }
                            else
                            {
                                metadata.ParentRelationship = OperationState.Conflict;
                            }
                            await _mutationClient.UpdateIssueBodyAsync(
                                repository,
                                issue.Number,
                                ImporterMetadata.Update(issue.Body, metadata),
                                cancellationToken);
                        }
                    }
                }

                report.Items.Add(new ImportPlanItem
                {
                    Item = item,
                    ExistingIssue = issue,
                    Operations = metadata,
                    Classification = metadata.IssueType == OperationState.Conflict ||
                                     metadata.NativePriority == OperationState.Conflict ||
                                     metadata.ProjectMembership == OperationState.Conflict ||
                                     metadata.ProjectStatus == OperationState.Conflict ||
                                     metadata.ParentRelationship == OperationState.Conflict
                        ? ImportClassification.CONFLICT
                        : exact is not null
                        ? ImportClassification.RESUME
                        : ImportClassification.CREATE
                });
                if (item.Type == BacklogItemType.Epic)
                {
                    parentStates[item.Id] = ImportClassification.CREATE;
                }
            }
            catch (Exception ex)
            {
                var failed = new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.CONFLICT,
                    FailureCause = ex.Message
                };
                report.Items.Add(failed);
                if (item.Type == BacklogItemType.Epic)
                {
                    parentStates[item.Id] = ImportClassification.CONFLICT;
                }
            }
        }

        return report;
    }
}
