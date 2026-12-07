using System.Globalization;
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
        var field = environment.NativePriority.Field;
        if (item.Priority is not null &&
            field.Availability == AvailabilityState.Available &&
            field.Id is not null)
        {
            var priority = environment.NativePriority.Options.FirstOrDefault(option =>
                option.Name == item.Priority &&
                option.Availability == OptionAvailability.Available);
            if (priority is not null)
            {
                if (!long.TryParse(field.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var fieldId) ||
                    fieldId <= 0)
                {
                    throw new InvalidOperationException("The discovered native Priority field ID must be a positive integer.");
                }

                await _mutationClient.SetNativePriorityAsync(
                    repository,
                    issue.Number,
                    fieldId,
                    priority.Name,
                    cancellationToken);
            }
        }
    }
}
