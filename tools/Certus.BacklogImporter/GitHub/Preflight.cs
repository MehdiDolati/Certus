using System.Globalization;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public sealed record PreflightResult(bool Success, IReadOnlyList<string> Errors, GitHubEnvironment? Environment)
{
    public IReadOnlyList<string> UnverifiedPermissions { get; init; } = [];
}

public static class Preflight
{
    private static readonly string[] RequiredPriorities = ["Urgent", "High", "Medium", "Low"];
    private static readonly string[] RequiredStatuses =
        ["Backlog", "Ready", "In Progress", "In Review", "Done", "Canceled"];

    public static PreflightResult Validate(
        GitHubEnvironment? environment,
        bool authenticated,
        bool repositoryAccessible,
        GitHubReadCapabilities? capabilities = null)
    {
        var errors = new List<string>();
        var unverified = new List<string>();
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
            if (environment.NativePriority.Field.Availability != AvailabilityState.Available)
            {
                errors.Add("Native Priority field is unavailable.");
            }
            else if (!long.TryParse(environment.NativePriority.Field.Id, NumberStyles.None, CultureInfo.InvariantCulture,
                         out var priorityFieldId) || priorityFieldId <= 0)
            {
                errors.Add("Native Priority field must have a positive numeric ID.");
            }
            else if (!HasAvailableOptions(environment.NativePriority.Options, RequiredPriorities))
            {
                errors.Add("Native Priority options are unavailable or incomplete.");
            }
            if (environment.Status.Options.Count == 0)
            {
                errors.Add("Project Status options are unavailable.");
            }
            else if (!HasAvailableOptions(environment.Status.Options, RequiredStatuses))
            {
                errors.Add("Project Status options do not include every supported backlog status.");
            }
        }
        if (capabilities is not null)
        {
            var permissions = capabilities.RepositoryCapabilities
                .Concat(capabilities.ProjectCapabilities)
                .Concat(capabilities.IssueTypeCapabilities)
                .Concat(capabilities.NativePriorityCapabilities)
                .Concat(capabilities.SubIssueCapabilities);
            foreach (var permission in permissions)
            {
                if (permission.State == AvailabilityState.Unavailable)
                {
                    errors.Add(DescribePermission(permission, "unavailable"));
                }
                else if (permission.State == AvailabilityState.Unknown)
                {
                    unverified.Add(DescribePermission(permission, "unverified"));
                }
            }
        }
        return new(errors.Count == 0, errors, environment) { UnverifiedPermissions = unverified };
    }

    private static string DescribePermission(PermissionCapability permission, string status)
    {
        var summary = $"{permission.Name} is {status}.";
        return permission.Evidence.Count == 0
            ? summary
            : $"{summary} {string.Join(" ", permission.Evidence.Select(evidence => $"{evidence.Source}: {evidence.Observation}"))}";
    }

    private static bool HasAvailableOptions(
        IReadOnlyList<GitHubFieldOption> options,
        IReadOnlyCollection<string> requiredNames) =>
        requiredNames.All(requiredName => options.Any(option =>
            option.Name == requiredName &&
            option.Availability == OptionAvailability.Available));
}
