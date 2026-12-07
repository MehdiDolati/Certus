using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.GitHub;

public class PreflightTests
{
    [Fact]
    public void Preflight_MissingSupportedPriorityOption_Should_Fail()
    {
        var result = Preflight.Validate(
            CreateEnvironment(
                priorityNames: ["High", "Medium", "Low"]),
            authenticated: true,
            repositoryAccessible: true);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("Native Priority options"));
    }

    [Fact]
    public void Preflight_MissingSupportedProjectStatusOption_Should_Fail()
    {
        var result = Preflight.Validate(
            CreateEnvironment(
                statusNames: ["Backlog", "Ready", "In Progress", "In Review", "Done"]),
            authenticated: true,
            repositoryAccessible: true);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("Project Status options"));
    }

    [Fact]
    public void Preflight_UnavailableSubIssueCapability_Should_Fail()
    {
        var evidence = Array.Empty<ReadEvidence>();
        var capabilities = new GitHubReadCapabilities(
            [new PermissionCapability("Repository", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Project", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Issue Types", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Native Priority", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Sub-issues", AvailabilityState.Unavailable, evidence)],
            evidence);

        var result = Preflight.Validate(
            new GitHubEnvironment(),
            authenticated: true,
            repositoryAccessible: true,
            capabilities);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("Sub-issues"));
    }

    [Fact]
    public void Preflight_UnavailableRepositoryMutation_Should_Fail()
    {
        var evidence = Array.Empty<ReadEvidence>();
        var capabilities = new GitHubReadCapabilities(
            [new PermissionCapability("Repository mutation", AvailabilityState.Unavailable, evidence)],
            [new PermissionCapability("Project", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Issue Types", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Native Priority", AvailabilityState.Available, evidence)],
            [new PermissionCapability("Sub-issues", AvailabilityState.Available, evidence)],
            evidence);

        var result = Preflight.Validate(
            new GitHubEnvironment(),
            authenticated: true,
            repositoryAccessible: true,
            capabilities);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("Repository mutation"));
    }

    private static GitHubEnvironment CreateEnvironment(
        IReadOnlyList<string>? priorityNames = null,
        IReadOnlyList<string>? statusNames = null)
    {
        var evidence = new[] { new ReadEvidence("test", "Configuration was read.") };
        var priorities = priorityNames ?? ["Urgent", "High", "Medium", "Low"];
        var statuses = statusNames ?? ["Backlog", "Ready", "In Progress", "In Review", "Done", "Canceled"];
        return new GitHubEnvironment
        {
            IssueTypes = new GitHubFieldContext(
                GitHubField.Unknown("Issue Type"),
                [
                    GitHubFieldOption.Available("epic", "Epic", evidence),
                    GitHubFieldOption.Available("feature", "Feature", evidence)
                ]),
            NativePriority = new GitHubFieldContext(
                GitHubField.Available("priority", "Priority"),
                priorities.Select((name, index) =>
                    GitHubFieldOption.Available($"priority-{index}", name, evidence)).ToArray()),
            Status = new GitHubFieldContext(
                GitHubField.Available("status", "Status"),
                statuses.Select((name, index) =>
                    GitHubFieldOption.Available($"status-{index}", name, evidence)).ToArray())
        };
    }
}
