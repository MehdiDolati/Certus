using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Discovery;

public static class ConflictClassifier
{
    public static string? DetectExistingDifference(GitHubIssue issue, BacklogItem item)
    {
        if (!string.IsNullOrWhiteSpace(issue.Title) &&
            !string.Equals(issue.Title, item.Title, StringComparison.Ordinal))
        {
            return "Existing Issue title differs from YAML; the manual title is preserved.";
        }
        if (issue.Body is not null &&
            !issue.Body.Contains(StableIdentityMarker.Format(item.Id), StringComparison.Ordinal))
        {
            return "Existing Issue body lacks the expected stable identity marker.";
        }
        return null;
    }

    public static string? Classify(
        IReadOnlyList<GitHubIssue> exactMatches,
        BacklogItem item,
        ImporterOperationMetadata? metadata)
    {
        if (exactMatches.Count > 1)
        {
            return "Multiple exact identity markers found.";
        }
        if (exactMatches.Count == 1 &&
            item.GitHub.IssueNumber is int mapped &&
            mapped != exactMatches[0].Number)
        {
            return "Mapped issue number differs from the exact marker match.";
        }
        if (exactMatches.Count == 1 && metadata is null)
        {
            return "Importer metadata is missing or malformed.";
        }
        return null;
    }
}
