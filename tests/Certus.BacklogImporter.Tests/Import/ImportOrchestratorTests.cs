using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Import;
using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.YAML;
using FluentAssertions;
using Moq;

namespace Certus.BacklogImporter.Tests.Import;

public class ImportOrchestratorTests
{
    private const string Repository = "example/backlog";
    private const string Project = "Roadmap";
    private const string BacklogPath = "backlog.yaml";
    private const int IssueNumber = 42;
    private readonly Mock<IGitHubReadClient> _readClient = new(MockBehavior.Strict);
    private readonly Mock<IGitHubMutationClient> _mutationClient = new(MockBehavior.Strict);
    private readonly Mock<IBacklogWriter> _writer = new(MockBehavior.Strict);

    public ImportOrchestratorTests()
    {
        _readClient.Setup(client => client.DiscoverEnvironmentAsync(Repository, Project, default))
            .ReturnsAsync(ReadResult<GitHubEnvironment>.Found(new GitHubEnvironment { ProjectId = "project-id" }));
    }

    [Fact]
    public async Task ApplyAsync_MarkerMatchWithoutMapping_Should_PersistBeforeResuming()
    {
        var epic = CreateEpic();
        var issue = SetUpMarkerMatch(epic);
        var operations = new List<string>();
        _writer.Setup(writer => writer.ReplaceIssueNumber(BacklogPath, epic.Id, IssueNumber))
            .Callback(() => operations.Add("persist"));
        SetUpResume(issue, () => operations.Add("resume"));

        var report = await ApplyAsync(epic);

        var result = report.Items.Should().ContainSingle().Subject;
        result.Classification.Should().Be(ImportClassification.RESUME);
        result.ExistingIssue.Should().BeSameAs(issue);
        operations.Should().Contain("resume");
        operations[0].Should().Be("persist");
        _mutationClient.Verify(client => client.CreateIssueAsync(Repository, It.IsAny<BacklogItem>(), It.IsAny<string>(), default), Times.Never);
    }

    [Fact]
    public async Task ApplyAsync_ValidatedExistingMapping_Should_NotRewriteMapping()
    {
        var epic = CreateEpic();
        epic.GitHub.IssueNumber = IssueNumber;
        var issue = CreateIssue(epic);
        _readClient.Setup(client => client.GetIssueAsync(Repository, IssueNumber, default))
            .ReturnsAsync(ReadResult<GitHubIssue>.Found(issue));
        SetUpResume(issue);

        var report = await ApplyAsync(epic);

        report.Items.Should().ContainSingle().Subject.Classification.Should().Be(ImportClassification.RESUME);
        _writer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ApplyAsync_RecoveryPersistenceFails_Should_ReportKnownIssueAndSkipChild()
    {
        var epic = CreateEpic();
        var feature = new BacklogItem
        {
            Id = "E1.1",
            Type = BacklogItemType.Feature,
            Parent = epic.Id,
            Title = "Child feature",
            Description = "Depends on the Epic mapping.",
            Scope = epic.Scope,
            Status = epic.Status
        };
        var issue = SetUpMarkerMatch(epic);
        _writer.Setup(writer => writer.ReplaceIssueNumber(BacklogPath, epic.Id, IssueNumber))
            .Throws(new IOException("Backlog is read-only."));

        var report = await ApplyAsync(feature, epic);

        report.Items.Select(result => result.Classification).Should().Equal(ImportClassification.CONFLICT, ImportClassification.SKIPPED);
        report.Items[0].ExistingIssue.Should().BeSameAs(issue);
        report.Render().Should().Contain("CONFLICT E1 #42")
            .And.Contain("https://github.com/example/backlog/issues/42")
            .And.Contain("YAML Issue-number persistence failed: Backlog is read-only.")
            .And.Contain("SKIPPED E1.1 - Required parent Epic 'E1' is unavailable.");
        _writer.Verify(writer => writer.ReplaceIssueNumber(BacklogPath, epic.Id, IssueNumber), Times.Once);
        _mutationClient.VerifyNoOtherCalls();
        _readClient.Verify(client => client.SearchIssuesByExactMarkerAsync(
            Repository, StableIdentityMarker.Format(feature.Id), default), Times.Never);
    }

    private Task<ImportReport> ApplyAsync(params BacklogItem[] items) =>
        new ImportOrchestrator(_readClient.Object, _mutationClient.Object, _writer.Object)
            .ApplyAsync(BacklogPath, Repository, Project, new BacklogDocument { Items = items });

    private GitHubIssue SetUpMarkerMatch(BacklogItem item)
    {
        var issue = CreateIssue(item);
        _readClient.Setup(client => client.SearchIssuesByExactMarkerAsync(Repository, StableIdentityMarker.Format(item.Id), default))
            .ReturnsAsync(ReadResult<IReadOnlyList<GitHubIssue>>.Found([issue]));
        return issue;
    }

    private void SetUpResume(GitHubIssue issue, Action? onResume = null)
    {
        var live = new LiveIssueState(issue, LiveValue<GitHubFieldOption>.Unset([]), LiveValue<GitHubFieldOption>.Unset([]),
            LiveValue<GitHubFieldOption>.Unset([]), LiveValue<ProjectMembership>.Set(new ProjectMembership(true, []), []), []);
        _readClient.Setup(client => client.GetLiveIssueStateAsync(Repository, IssueNumber, default))
            .ReturnsAsync(ReadResult<LiveIssueState>.Found(live));
        _mutationClient.Setup(client => client.UpdateIssueBodyAsync(Repository, IssueNumber, It.IsAny<string>(), default))
            .Callback(() => onResume?.Invoke())
            .Returns(Task.CompletedTask);
        _mutationClient.Setup(client => client.AddToProjectAsync("project-id", issue, default))
            .ReturnsAsync("project-item-id");
    }

    private static BacklogItem CreateEpic() => new()
    {
        Id = "E1",
        Type = BacklogItemType.Epic,
        Title = "Example epic",
        Description = "Issue created on a previous Apply run.",
        Scope = "mandatory-release-1",
        Status = "Backlog"
    };

    private static GitHubIssue CreateIssue(BacklogItem item) => new()
    {
        Number = IssueNumber,
        Body = IssueMapper.MapBody(item)
    };
}
