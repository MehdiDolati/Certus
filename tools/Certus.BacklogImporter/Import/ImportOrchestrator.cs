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

            var marker = StableIdentityMarker.Format(item.Id);
            var exactResult = await _readClient.SearchIssuesByExactMarkerAsync(
                repository,
                marker,
                cancellationToken);

            if (exactResult.Outcome == ReadOutcome.Ambiguous)
            {
                report.Items.Add(new ImportPlanItem
                {
                    Item = item,
                    Classification = ImportClassification.CONFLICT,
                    FailureCause = "Multiple exact identity markers found."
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
                ? exactResult.Value!
                : Array.Empty<GitHubIssue>();

            try
            {
                GitHubIssue issue;
                ImporterOperationMetadata metadata;
                if (exact.Count == 1)
                {
                    issue = exact[0];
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
                        continue;
                    }
                    metadata = metadataResult.Metadata!;
                }
                else
                {
                    metadata = new ImporterOperationMetadata();
                    issue = await _mutationClient.CreateIssueAsync(repository, item, IssueMapper.MapBody(item), cancellationToken);
                    _writer.ReplaceIssueNumber(backlogPath, item.Id, issue.Number);
                    metadata.IssueCreated = OperationState.Completed;
                }

                var issueType = environment.IssueTypes.Options.FirstOrDefault(option =>
                    option.Name == item.Type.ToString() &&
                    option.Availability == OptionAvailability.Available);
                if (metadata.IssueType != OperationState.Completed &&
                    issueType is not null)
                {
                    await _mutationClient.SetIssueTypeAsync(repository, issue, issueType.Id, cancellationToken);
                    metadata.IssueType = OperationState.Completed;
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
                    await _mutationClient.SetNativePriorityAsync(
                        repository,
                        issue.Number,
                        environment.NativePriority.Field.Id!,
                        priority.Id,
                        cancellationToken);
                    metadata.NativePriority = OperationState.Completed;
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
                await projectOperations.AddAndSetStatusAsync(environment, issue, item.Status, cancellationToken);
                metadata.ProjectMembership = OperationState.Completed;
                metadata.ProjectStatus = environment.Status.Options.Any(option =>
                    option.Name == item.Status &&
                    option.Availability == OptionAvailability.Available)
                    ? OperationState.Completed
                    : OperationState.Conflict;

                if (item.Type == BacklogItemType.Feature &&
                    item.Parent is not null)
                {
                    var parent = report.Items.FirstOrDefault(candidate =>
                        candidate.Item.Id == item.Parent &&
                        candidate.ExistingIssue is not null);
                    if (parent?.ExistingIssue is not null)
                    {
                        await _mutationClient.AddSubIssueAsync(
                            repository,
                            parent.ExistingIssue.Number,
                            issue.DatabaseId,
                            cancellationToken);
                        metadata.ParentRelationship = OperationState.Completed;
                    }
                }

                report.Items.Add(new ImportPlanItem
                {
                    Item = item,
                    ExistingIssue = issue,
                    Operations = metadata,
                    Classification = exact.Count == 1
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
