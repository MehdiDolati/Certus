using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed record PreflightResult(bool Success, IReadOnlyList<string> Errors, GitHubEnvironment? Environment);

public static class Preflight
{
    public static PreflightResult Validate(
        GitHubEnvironment? environment,
        bool authenticated,
        bool repositoryAccessible,
        GitHubReadCapabilities? capabilities = null)
    {
        var errors = new List<string>();
        if (!authenticated)
        {
            errors.Add("GitHub authentication is unavailable.");
        }
        if (!repositoryAccessible)
        {
            errors.Add("Repository access is unavailable.");
        }
        if (environment is null)
        {
            errors.Add("Certus Project or repository configuration is unavailable.");
        }
        else
        {
            if (!environment.IssueTypes.Options.Any(option =>
                    option.Name == "Epic" &&
                    option.Availability == OptionAvailability.Available) ||
                !environment.IssueTypes.Options.Any(option =>
                    option.Name == "Feature" &&
                    option.Availability == OptionAvailability.Available))
            {
                errors.Add("Native Issue Types Epic and Feature must both be enabled.");
            }
            if (environment.NativePriority.Field.Availability != AvailabilityState.Available ||
                string.IsNullOrWhiteSpace(environment.NativePriority.Field.Id))
            {
                errors.Add("Native Priority field is unavailable.");
            }
            if (environment.Status.Options.Count == 0)
            {
                errors.Add("Project Status options are unavailable.");
            }
        }
        if (capabilities is not null)
        {
            if (capabilities.RepositoryCapabilities.Any(capability =>
                capability.State == AvailabilityState.Unavailable))
            {
                errors.Add("Repository mutation permission capability is unavailable.");
            }
            if (capabilities.ProjectCapabilities.Any(capability =>
                capability.State == AvailabilityState.Unavailable))
            {
                errors.Add("Project mutation or permission capability is unavailable.");
            }
            if (capabilities.SubIssueCapabilities.Any(capability =>
                capability.State == AvailabilityState.Unavailable))
            {
                errors.Add("Sub-issues capability is unavailable.");
            }
        }
        return new(errors.Count == 0, errors, environment);
    }
}
