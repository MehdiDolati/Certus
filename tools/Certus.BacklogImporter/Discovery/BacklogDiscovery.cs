using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Discovery;

public static class BacklogDiscovery
{
    public static IReadOnlyList<GitHubIssue> DiscoverExactMarkers(
        IReadOnlyList<GitHubIssue> issues,
        string immutableId)
    {
        var marker = StableIdentityMarker.Format(immutableId);
        return issues.Where(issue => issue.Body?.Contains(marker, StringComparison.Ordinal) == true).ToArray();
    }

    public static async Task<ReadResult<GitHubIssue>> ResolveAsync(
        IGitHubReadClient readClient,
        string repository,
        BacklogItem item,
        CancellationToken cancellationToken = default)
    {
        var marker = StableIdentityMarker.Format(item.Id);
        if (item.GitHub.IssueNumber is int mappedIssueNumber)
        {
            var mapped = await readClient.GetIssueAsync(repository, mappedIssueNumber, cancellationToken);
            if (!mapped.IsFound)
            {
                return ReadResult<GitHubIssue>.Ambiguous(
                    $"Mapped Issue #{mappedIssueNumber} is missing, inaccessible, or cannot be resolved.");
            }

            var issue = mapped.Value!;
            if (issue.Body?.Contains(marker, StringComparison.Ordinal) != true)
            {
                return ReadResult<GitHubIssue>.Ambiguous(
                    $"Mapped Issue #{mappedIssueNumber} lacks the exact stable marker '{marker}'.");
            }

            return ReadResult<GitHubIssue>.Found(issue);
        }

        var matches = await readClient.SearchIssuesByExactMarkerAsync(repository, marker, cancellationToken);
        if (matches.Outcome == ReadOutcome.Found && matches.Value!.Count == 1)
        {
            return ReadResult<GitHubIssue>.Found(matches.Value[0]);
        }
        if (matches.Outcome == ReadOutcome.Ambiguous)
        {
            return ReadResult<GitHubIssue>.Ambiguous("Multiple Issues contain the exact stable marker.");
        }
        if (matches.Outcome is ReadOutcome.Inaccessible or ReadOutcome.ApiFailure)
        {
            return ReadResult<GitHubIssue>.ApiFailure(matches.Message ?? "GitHub Issue discovery failed.");
        }
        return ReadResult<GitHubIssue>.NotFound("No Issue contained the exact stable marker.");
    }
}
