using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.GitHub;

public class PreflightTests
{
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
}
