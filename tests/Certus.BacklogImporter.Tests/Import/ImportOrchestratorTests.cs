using Certus.BacklogImporter.Discovery;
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
    private const string ProjectId = "selected-project-id";
    private const string ProjectItemId = "existing-project-item-id";
    private const string StatusFieldId = "status-id";
    private const string BacklogPath = "backlog.yaml";
    private const int IssueNumber = 42;
    private const long PriorityFieldId = 123;
    private static readonly GitHubFieldOption EpicType = AvailableOption("epic-type-id", "Epic");
    private static readonly GitHubFieldOption BacklogStatus = AvailableOption("backlog-status-id", "Backlog");
    private static readonly GitHubFieldOption DoneStatus = AvailableOption("done-status-id", "Done");
    private readonly GitHubEnvironment _environment = new()
    {
        ProjectId = ProjectId,
        IssueTypes = new(GitHubField.Available("issue-types", "Issue Type"), [EpicType]),
        NativePriority = new(GitHubField.Available("123", "Priority"), [AvailableOption("option-id-not-name", "High")]),
        Status = new(GitHubField.Available(StatusFieldId, "Status"), [BacklogStatus, DoneStatus])
    };
    private readonly Mock<IGitHubReadClient> _readClient = new(MockBehavior.Strict);
    private readonly Mock<IGitHubMutationClient> _mutationClient = new(MockBehavior.Strict);
    private readonly Mock<IBacklogWriter> _writer = new(MockBehavior.Strict);

    public ImportOrchestratorTests()
    {
        _readClient.Setup(client => client.DiscoverEnvironmentAsync(Repository, Project, default))
            .ReturnsAsync(ReadResult<GitHubEnvironment>.Found(_environment));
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
        SetUpMappedLookup(issue);
        SetUpResume(issue);

        var report = await ApplyAsync(epic);

        report.Items.Should().ContainSingle().Subject.Classification.Should().Be(ImportClassification.RESUME);
        _writer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ApplyAsync_RecoveryPersistenceFails_Should_ReportKnownIssueAndSkipChild()
    {
        var epic = CreateEpic();
        var feature = CreateFeature("E1.1", epic.Id);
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

    [Fact]
    public async Task ApplyAsync_ThrownAndReturnedEpicConflicts_Should_KeepKnownIssuesAndSkipOnlyTheirChildren()
    {
        var priorityEpic = CreateEpic();
        priorityEpic.Priority = "High";
        var priorityIssue = SetUpMappedIssue(priorityEpic, 42, new ImporterOperationMetadata
        {
            IssueCreated = OperationState.Completed,
            IssueType = OperationState.Completed
        });
        SetUpLiveIssue(priorityIssue, PriorityFieldId);
        _mutationClient.Setup(client => client.SetNativePriorityAsync(Repository, 42, PriorityFieldId, "High", default))
            .ThrowsAsync(new InvalidOperationException("HTTP 422: Priority write rejected."));

        var projectEpic = CreateEpic("E2");
        var projectIssue = SetUpMappedIssue(projectEpic, 43, ReadyForProject());
        _readClient.Setup(client => client.ReadIssueProjectStateAsync(ProjectId, projectIssue.NodeId, StatusFieldId, default))
            .ReturnsAsync(ReadResult<IssueProjectState>.Inaccessible("Selected Project membership read denied."));

        var unrelated = CreateFeature("E3", parent: null);
        unrelated.Dependencies = [priorityEpic.Id, projectEpic.Id];
        var unrelatedIssue = SetUpMappedIssue(unrelated, 44, ReadyForProject());
        SetUpProjectRead(unrelatedIssue, LiveValue<GitHubFieldOption>.Unset([]));
        SetUpBodyUpdates(unrelatedIssue);
        _mutationClient.Setup(client => client.SetProjectStatusAsync(ProjectId, ProjectItemId, StatusFieldId, BacklogStatus.Id, default))
            .Returns(Task.CompletedTask);

        var childOfPriority = CreateFeature("E1.1", priorityEpic.Id);
        var childOfProject = CreateFeature("E2.1", projectEpic.Id);
        var report = await ApplyWithEnvironmentAsync(childOfPriority, unrelated, childOfProject, priorityEpic, projectEpic);

        report.Items.Select(result => (result.Item.Id, result.Classification)).Should().Equal(
            ("E1", ImportClassification.CONFLICT), ("E2", ImportClassification.CONFLICT),
            ("E1.1", ImportClassification.SKIPPED), ("E3", ImportClassification.RESUME), ("E2.1", ImportClassification.SKIPPED));
        report.Items[0].ExistingIssue.Should().BeSameAs(priorityIssue);
        report.Items[0].FailureCause.Should().Contain("Native Priority").And.Contain("HTTP 422");
        report.Items[1].ExistingIssue.Should().BeSameAs(projectIssue);
        report.Items[1].FailureCause.Should().Contain("Project membership").And.Contain("Selected Project membership read denied.");
        report.Render().Should().Contain("https://github.com/example/backlog/issues/42")
            .And.Contain("https://github.com/example/backlog/issues/43");
        _mutationClient.Verify(client => client.SetNativePriorityAsync(Repository, 42, PriorityFieldId, "High", default), Times.Once);
        _mutationClient.Verify(client => client.SetProjectStatusAsync(ProjectId, ProjectItemId, StatusFieldId, BacklogStatus.Id, default), Times.Once);
        foreach (var child in new[] { childOfPriority, childOfProject })
        {
            _readClient.Verify(client => client.SearchIssuesByExactMarkerAsync(Repository, StableIdentityMarker.Format(child.Id), default), Times.Never);
        }
        _mutationClient.Verify(client => client.CreateIssueAsync(Repository, It.IsAny<BacklogItem>(), It.IsAny<string>(), default), Times.Never);
        _readClient.Verify(client => client.DiscoverEnvironmentAsync(It.IsAny<string>(), It.IsAny<string>(), default), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyAsync_ProjectAddFailsAfterCreationAndSave_Should_ReportSideEffectsAndResumeWithoutDuplication(bool statusAlreadyDiffers)
    {
        var epic = CreateEpic();
        var issue = CreateIssue(epic);
        var marker = StableIdentityMarker.Format(epic.Id);
        var steps = new List<string>();
        int? savedNumber = null;
        _readClient.Setup(client => client.SearchIssuesByExactMarkerAsync(Repository, marker, default))
            .ReturnsAsync(ReadResult<IReadOnlyList<GitHubIssue>>.NotFound("No exact marker."));
        _mutationClient.Setup(client => client.CreateIssueAsync(Repository, epic, It.Is<string>(body => body.Contains(marker)), default))
            .Callback(() => steps.Add("create"))
            .ReturnsAsync(issue);
        _writer.Setup(writer => writer.ReplaceIssueNumber(BacklogPath, epic.Id, IssueNumber))
            .Callback<string, string, int>((_, _, number) =>
            {
                savedNumber = number;
                steps.Add("save YAML");
            });
        SetUpLiveIssue(issue);
        SetUpBodyUpdates(issue, () => steps.Add("checkpoint"));
        var adds = 0;
        _mutationClient.Setup(client => client.AddToProjectAsync(ProjectId, issue, default))
            .Returns(() =>
            {
                steps.Add("add to Project");
                return ++adds == 1
                    ? Task.FromException<string>(new InvalidOperationException("Project insertion denied."))
                    : Task.FromResult(ProjectItemId);
            });

        var failed = await ApplyWithEnvironmentAsync(epic);

        var failure = failed.Items.Should().ContainSingle().Subject;
        failure.Classification.Should().Be(ImportClassification.CONFLICT);
        failure.ExistingIssue.Should().BeSameAs(issue);
        failure.Operations.IssueCreated.Should().Be(OperationState.Completed);
        failed.Render().Should().Contain("CREATE=0")
            .And.Contain("CONFLICT E1 #42")
            .And.Contain("https://github.com/example/backlog/issues/42")
            .And.Contain("Project membership").And.Contain("Project insertion denied.")
            .And.Contain("Issue created").And.Contain("YAML mapping saved");
        steps.Take(2).Should().Equal("create", "save YAML");
        steps[^1].Should().Be("add to Project");
        issue.Body.Should().Contain(marker);

        var reloaded = CreateEpic();
        reloaded.GitHub.IssueNumber = savedNumber;
        SetUpMappedLookup(issue);
        var statusReads = 0;
        _readClient.Setup(client => client.ReadIssueProjectStateAsync(ProjectId, issue.NodeId, StatusFieldId, default))
            .ReturnsAsync(() =>
            {
                steps.Add("read Project state");
                return ++statusReads == 1
                    ? ReadResult<IssueProjectState>.Found(new(null, false, LiveValue<GitHubFieldOption>.Unset([])))
                    : ProjectState(statusAlreadyDiffers ? LiveValue<GitHubFieldOption>.Set(DoneStatus, []) : LiveValue<GitHubFieldOption>.Unset([]));
            });
        _mutationClient.Setup(client => client.SetProjectStatusAsync(ProjectId, ProjectItemId, StatusFieldId, BacklogStatus.Id, default))
            .Callback(() => steps.Add("set Status"))
            .Returns(Task.CompletedTask);
        steps.Clear();

        var retried = await ApplyWithEnvironmentAsync(reloaded);

        var retry = retried.Items.Should().ContainSingle().Subject;
        retry.Classification.Should().Be(statusAlreadyDiffers ? ImportClassification.CONFLICT : ImportClassification.RESUME);
        retry.ExistingIssue.Should().BeSameAs(issue);
        steps.Should().Equal(statusAlreadyDiffers
            ? new[] { "read Project state", "add to Project", "checkpoint", "read Project state" }
            : new[] { "read Project state", "add to Project", "checkpoint", "read Project state", "set Status", "checkpoint" });
        if (statusAlreadyDiffers)
        {
            retry.FailureCause.Should().Contain("Project Status").And.Contain("Done");
        }
        _mutationClient.Verify(client => client.CreateIssueAsync(Repository, It.IsAny<BacklogItem>(), It.IsAny<string>(), default), Times.Once);
        _writer.Verify(writer => writer.ReplaceIssueNumber(BacklogPath, epic.Id, IssueNumber), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyAsync_StatusWriteFailsForExistingMember_Should_CheckpointAndRetryOnlyProvenUnsetStatus(bool statusUnreadableOnRetry)
    {
        var epic = CreateEpic();
        var issue = SetUpMappedIssue(epic, IssueNumber, ReadyForProject());
        var unset = LiveValue<GitHubFieldOption>.Unset([]);
        var unreadable = LiveValue<GitHubFieldOption>.Unreadable([new("Project read", "Status response was incomplete.")]);
        _readClient.SetupSequence(client => client.ReadIssueProjectStateAsync(ProjectId, issue.NodeId, StatusFieldId, default))
            .ReturnsAsync(ProjectState(unset))
            .ReturnsAsync(ProjectState(statusUnreadableOnRetry ? unreadable : unset));
        SetUpBodyUpdates(issue);
        var membershipStatesAtStatusWrite = new List<OperationState>();
        _mutationClient.Setup(client => client.SetProjectStatusAsync(ProjectId, ProjectItemId, StatusFieldId, BacklogStatus.Id, default))
            .Returns(() =>
            {
                membershipStatesAtStatusWrite.Add(ImporterMetadata.TryParse(issue.Body).Metadata!.ProjectMembership);
                return membershipStatesAtStatusWrite.Count == 1
                    ? Task.FromException(new InvalidOperationException("Status update denied."))
                    : Task.CompletedTask;
            });

        var failed = await ApplyWithEnvironmentAsync(epic);
        var failure = failed.Items.Should().ContainSingle().Subject;
        failure.Classification.Should().Be(ImportClassification.CONFLICT);
        failure.FailureCause.Should().Contain("Project Status").And.Contain("Status update denied.");
        failure.Operations.ProjectMembership.Should().Be(OperationState.Completed);
        ImporterMetadata.TryParse(issue.Body).Metadata!.ProjectMembership.Should().Be(OperationState.Completed);

        var retried = await ApplyWithEnvironmentAsync(epic);
        var retry = retried.Items.Should().ContainSingle().Subject;

        retry.Classification.Should().Be(statusUnreadableOnRetry ? ImportClassification.CONFLICT : ImportClassification.RESUME);
        if (statusUnreadableOnRetry)
        {
            retry.FailureCause.Should().Contain("Project Status").And.Contain("Status response was incomplete.");
            membershipStatesAtStatusWrite.Should().Equal(OperationState.Completed);
        }
        else
        {
            membershipStatesAtStatusWrite.Should().Equal(OperationState.Completed, OperationState.Completed);
        }
        _mutationClient.Verify(client => client.AddToProjectAsync(It.IsAny<string>(), It.IsAny<GitHubIssue>(), default), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyAsync_UnsafeExistingProjectState_Should_NotMutateTheSelectedProject(bool isArchived)
    {
        var epic = CreateEpic();
        var metadata = ReadyForProject();
        metadata.ProjectMembership = isArchived ? OperationState.Pending : OperationState.Completed;
        var issue = SetUpMappedIssue(epic, IssueNumber, metadata);
        _readClient.Setup(client => client.ReadIssueProjectStateAsync(ProjectId, issue.NodeId, StatusFieldId, default))
            .ReturnsAsync(ReadResult<IssueProjectState>.Found(new(isArchived ? ProjectItemId : null, isArchived,
                LiveValue<GitHubFieldOption>.Unset([]))));

        var result = (await ApplyWithEnvironmentAsync(epic)).Items.Should().ContainSingle().Subject;

        result.Classification.Should().Be(ImportClassification.CONFLICT);
        result.ExistingIssue.Should().BeSameAs(issue);
        result.FailureCause.Should().Contain(isArchived ? "archived" : "no longer");
        _mutationClient.VerifyNoOtherCalls();
    }

    private Task<ImportReport> ApplyAsync(params BacklogItem[] items) =>
        new ImportOrchestrator(_readClient.Object, _mutationClient.Object, _writer.Object)
            .ApplyAsync(BacklogPath, Repository, Project, new BacklogDocument { Items = items });

    private Task<ImportReport> ApplyWithEnvironmentAsync(params BacklogItem[] items) =>
        new ImportOrchestrator(_readClient.Object, _mutationClient.Object, _writer.Object)
            .ApplyAsync(BacklogPath, Repository, _environment, new BacklogDocument { Items = items });

    private GitHubIssue SetUpMarkerMatch(BacklogItem item)
    {
        var issue = CreateIssue(item);
        _readClient.Setup(client => client.SearchIssuesByExactMarkerAsync(Repository, StableIdentityMarker.Format(item.Id), default))
            .ReturnsAsync(ReadResult<IReadOnlyList<GitHubIssue>>.Found([issue]));
        return issue;
    }

    private GitHubIssue SetUpMappedIssue(BacklogItem item, int issueNumber, ImporterOperationMetadata metadata)
    {
        item.GitHub.IssueNumber = issueNumber;
        var issue = CreateIssue(item, issueNumber);
        issue.Body = ImporterMetadata.Update(issue.Body, metadata);
        SetUpMappedLookup(issue);
        return issue;
    }

    private void SetUpMappedLookup(GitHubIssue issue) =>
        _readClient.Setup(client => client.GetIssueAsync(Repository, issue.Number, default))
            .ReturnsAsync(ReadResult<GitHubIssue>.Found(issue));

    private void SetUpResume(GitHubIssue issue, Action? onResume = null)
    {
        SetUpLiveIssue(issue);
        SetUpProjectRead(issue, LiveValue<GitHubFieldOption>.Set(BacklogStatus, []));
        SetUpBodyUpdates(issue, onResume);
    }

    private void SetUpLiveIssue(GitHubIssue issue, long? priorityFieldId = null) =>
        _readClient.Setup(client => client.GetLiveIssueStateAsync(Repository, issue.Number, priorityFieldId, default))
            .ReturnsAsync(ReadResult<LiveIssueState>.Found(new(issue,
                LiveValue<GitHubFieldOption>.Set(EpicType, []), LiveValue<GitHubFieldOption>.Unset([]), [])));

    private void SetUpProjectRead(GitHubIssue issue, LiveValue<GitHubFieldOption> status) =>
        _readClient.Setup(client => client.ReadIssueProjectStateAsync(ProjectId, issue.NodeId, StatusFieldId, default))
            .ReturnsAsync(ProjectState(status));

    private void SetUpBodyUpdates(GitHubIssue issue, Action? onUpdate = null) =>
        _mutationClient.Setup(client => client.UpdateIssueBodyAsync(Repository, issue.Number, It.IsAny<string>(), default))
            .Callback<string, int, string, CancellationToken>((_, _, body, _) =>
            {
                issue.Body = body;
                onUpdate?.Invoke();
            })
            .Returns(Task.CompletedTask);

    private static ReadResult<IssueProjectState> ProjectState(LiveValue<GitHubFieldOption> status) =>
        ReadResult<IssueProjectState>.Found(new(ProjectItemId, false, status));

    private static ImporterOperationMetadata ReadyForProject() => new()
    {
        IssueCreated = OperationState.Completed,
        IssueType = OperationState.Completed,
        NativePriority = OperationState.Completed
    };

    private static GitHubFieldOption AvailableOption(string id, string name) =>
        GitHubFieldOption.Available(id, name, [new("test", "Configured option.")]);

    private static BacklogItem CreateEpic(string id = "E1") => new()
    {
        Id = id,
        Type = BacklogItemType.Epic,
        Title = "Example epic",
        Description = "Example import item.",
        Scope = "mandatory-release-1",
        Status = "Backlog"
    };

    private static BacklogItem CreateFeature(string id, string? parent) => new()
    {
        Id = id,
        Type = BacklogItemType.Feature,
        Parent = parent,
        Title = "Example feature",
        Description = "Example import item.",
        Scope = "mandatory-release-1",
        Status = "Backlog"
    };

    private static GitHubIssue CreateIssue(BacklogItem item, int issueNumber = IssueNumber) => new()
    {
        Number = issueNumber,
        NodeId = $"issue-node-{issueNumber}",
        Body = IssueMapper.MapBody(item)
    };
}
