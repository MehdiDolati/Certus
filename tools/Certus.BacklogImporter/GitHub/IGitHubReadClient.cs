using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public interface IGitHubReadClient
{
    Task<ReadResult<AuthenticatedIdentity>> GetAuthenticatedIdentityAsync(CancellationToken cancellationToken = default);
    Task<ReadResult<RepositoryAccess>> GetRepositoryAccessAsync(string repository, CancellationToken cancellationToken = default);
    Task<ReadResult<GitHubIssue>> GetIssueAsync(string repository, int issueNumber, CancellationToken cancellationToken = default);
    Task<ReadResult<IReadOnlyList<GitHubIssue>>> SearchIssuesByExactMarkerAsync(
        string repository,
        string exactMarker,
        CancellationToken cancellationToken = default);
    Task<ReadResult<GitHubEnvironment>> DiscoverEnvironmentAsync(
        string repository,
        string project,
        CancellationToken cancellationToken = default);
    Task<ReadResult<IssueProjectState>> ReadIssueProjectStateAsync(
        string projectId,
        string issueNodeId,
        string statusFieldId,
        CancellationToken cancellationToken = default);
    Task<ReadResult<IReadOnlyList<GitHubIssue>>> ReadSubIssuesAsync(
        string repository,
        int parentIssueNumber,
        CancellationToken cancellationToken = default);
    Task<ReadResult<LiveIssueState>> GetLiveIssueStateAsync(
        string repository,
        int issueNumber,
        long? nativePriorityFieldId,
        CancellationToken cancellationToken = default);
    Task<ReadResult<GitHubReadCapabilities>> DiscoverReadCapabilitiesAsync(
        string repository,
        GitHubEnvironment environment,
        CancellationToken cancellationToken = default);
}
