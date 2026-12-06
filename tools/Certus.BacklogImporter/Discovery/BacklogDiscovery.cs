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
}
