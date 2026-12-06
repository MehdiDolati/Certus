using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed class ProjectOperations
{
    private readonly IGitHubMutationClient _mutationClient;

    public ProjectOperations(IGitHubMutationClient mutationClient)
    {
        _mutationClient = mutationClient;
    }

    public async Task<string> AddAndSetStatusAsync(
        GitHubEnvironment environment,
        GitHubIssue issue,
        string status,
        CancellationToken cancellationToken = default)
    {
        var projectItemId = await _mutationClient.AddToProjectAsync(environment.ProjectId, issue, cancellationToken);
        var statusOption = environment.Status.Options.FirstOrDefault(option =>
            option.Name == status &&
            option.Availability == OptionAvailability.Available);
        if (environment.Status.Field.Availability == AvailabilityState.Available &&
            statusOption is not null)
        {
            await _mutationClient.SetProjectStatusAsync(
                environment.ProjectId,
                projectItemId,
                environment.Status.Field.Id!,
                statusOption.Id,
                cancellationToken);
        }
        return projectItemId;
    }
}
