using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.GitHub;

public interface IGitHubMutationClient
{
    Task<GitHubIssue> CreateIssueAsync(string repository, BacklogItem item, string body, CancellationToken cancellationToken = default);
    Task UpdateIssueBodyAsync(string repository, int issueNumber, string body, CancellationToken cancellationToken = default);
    Task SetIssueTypeAsync(string repository, GitHubIssue issue, string issueTypeId, CancellationToken cancellationToken = default);
    Task SetNativePriorityAsync(string repository, int issueNumber, string fieldId, string optionId, CancellationToken cancellationToken = default);
    Task<string> AddToProjectAsync(string projectId, GitHubIssue issue, CancellationToken cancellationToken = default);
    Task SetProjectStatusAsync(string projectId, string itemId, string statusFieldId, string statusOptionId, CancellationToken cancellationToken = default);
    Task AddSubIssueAsync(string repository, int parentIssueNumber, long childDatabaseId, CancellationToken cancellationToken = default);
}
