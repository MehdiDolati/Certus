using Certus.BacklogImporter.GitHub;

namespace Certus.BacklogImporter.GitHub;

public sealed class SubIssueOperations
{
    private readonly IGitHubMutationClient _mutationClient;

    public SubIssueOperations(IGitHubMutationClient mutationClient)
    {
        _mutationClient = mutationClient;
    }

    public Task AddAsync(
        string repository,
        int parentIssueNumber,
        long childDatabaseId,
        CancellationToken cancellationToken = default) =>
        _mutationClient.AddSubIssueAsync(repository, parentIssueNumber, childDatabaseId, cancellationToken);
}
