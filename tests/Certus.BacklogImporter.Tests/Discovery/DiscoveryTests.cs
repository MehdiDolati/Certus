using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Discovery;

public class DiscoveryTests
{
    [Fact]
    public void DiscoverExactMarkers_MarkerAndTitleMismatch_Should_ReuseOnlyMarker()
    {
        var marker = StableIdentityMarker.Format("E1");
        var issues = new[]
        {
            new GitHubIssue { Number = 10, Title = "Wrong title", Body = $"Description{Environment.NewLine}{marker}" },
            new GitHubIssue { Number = 11, Title = "E1", Body = "No importer marker" }
        };

        var matches = BacklogDiscovery.DiscoverExactMarkers(issues, "E1");

        matches.Should().ContainSingle();
        matches[0].Number.Should().Be(10);
    }

    [Fact]
    public void DiscoverExactMarkers_DuplicateMarkers_Should_ReturnBoth()
    {
        var marker = StableIdentityMarker.Format("F1");
        var issues = new[]
        {
            new GitHubIssue { Number = 20, Body = marker },
            new GitHubIssue { Number = 21, Body = $"prefix {marker} suffix" }
        };

        BacklogDiscovery.DiscoverExactMarkers(issues, "F1").Should().HaveCount(2);
    }

    [Fact]
    public void ConflictClassifier_MappedMismatch_Should_ReturnConflict()
    {
        var item = new BacklogItem { Id = "E1", GitHub = new GitHubMapping { IssueNumber = 99 } };

        var cause = ConflictClassifier.Classify(
            [new GitHubIssue { Number = 100, Body = StableIdentityMarker.Format("E1") }],
            item,
            new ImporterOperationMetadata());

        cause.Should().Contain("Mapped issue number");
    }

    [Fact]
    public void DetectExistingDifference_ManualTitle_Should_PreserveAndReport()
    {
        var issue = new GitHubIssue
        {
            Title = "Manually renamed",
            Body = StableIdentityMarker.Format("E1")
        };
        var item = new BacklogItem { Id = "E1", Title = "YAML title" };

        var difference = ConflictClassifier.DetectExistingDifference(issue, item);

        difference.Should().Contain("manual title is preserved");
    }
}
