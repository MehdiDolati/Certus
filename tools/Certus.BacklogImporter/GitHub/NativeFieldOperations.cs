using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class NativeFieldOperations
{
    private readonly IGitHubMutationClient _mutationClient;

    public NativeFieldOperations(IGitHubMutationClient mutationClient)
    {
        _mutationClient = mutationClient;
    }

    public async Task SetIssueTypeAsync(
        string repository,
        GitHubEnvironment environment,
        GitHubIssue issue,
        BacklogItem item,
        CancellationToken cancellationToken = default)
    {
        var issueType = environment.IssueTypes.Options.FirstOrDefault(option =>
            option.Name == item.Type.ToString() &&
            option.Availability == OptionAvailability.Available);
        if (issueType is not null)
        {
            await _mutationClient.SetIssueTypeAsync(repository, issue, issueType.Id, cancellationToken);
        }
    }

    public async Task SetPriorityAsync(
        string repository,
        GitHubEnvironment environment,
        GitHubIssue issue,
        BacklogItem item,
        CancellationToken cancellationToken = default)
    {
        if (item.Priority is not null &&
            environment.NativePriority.Field.Availability == AvailabilityState.Available &&
            environment.NativePriority.Field.Id is not null)
        {
            var priority = environment.NativePriority.Options.FirstOrDefault(option =>
                option.Name == item.Priority &&
                option.Availability == OptionAvailability.Available);
            if (priority is not null)
            {
                await _mutationClient.SetNativePriorityAsync(
                    repository,
                    issue.Number,
                    environment.NativePriority.Field.Id,
                    priority.Id,
                    cancellationToken);
            }
        }
    }
}
