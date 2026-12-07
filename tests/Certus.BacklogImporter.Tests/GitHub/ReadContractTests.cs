using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using System.Reflection;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.GitHub;

public class ReadContractTests
{
    [Fact]
    public void ReadResult_AllOutcomes_Should_PreserveInvariant()
    {
        ReadResult<string>.Found("value").Outcome.Should().Be(ReadOutcome.Found);
        ReadResult<string>.Found("value").Value.Should().Be("value");
        ReadResult<string>.NotFound("missing").Outcome.Should().Be(ReadOutcome.NotFound);
        ReadResult<string>.Inaccessible("denied").Outcome.Should().Be(ReadOutcome.Inaccessible);
        ReadResult<string>.Ambiguous("multiple").Outcome.Should().Be(ReadOutcome.Ambiguous);
        ReadResult<string>.ApiFailure("failed").Outcome.Should().Be(ReadOutcome.ApiFailure);
        ReadResult<string>.NotFound("missing").Value.Should().BeNull();
    }

    [Fact]
    public void ReadResult_FoundWithNull_Should_RejectInvalidConstruction()
    {
        var action = () => ReadResult<string>.Found(null!);

        action.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void GitHubField_AllConstructionStates_Should_EnforceInvariant()
    {
        GitHubField.Available("field-id", "Status").Id.Should().Be("field-id");
        GitHubField.Unavailable("Status").Id.Should().BeNull();
        GitHubField.Unknown("Status").Id.Should().BeNull();

        var emptyAvailable = () => GitHubField.Available(" ", "Status");
        emptyAvailable.Should().Throw<ArgumentException>();
        var emptyAvailableName = () => GitHubField.Available("field-id", " ");
        emptyAvailableName.Should().Throw<ArgumentException>();
        var emptyUnavailableName = () => GitHubField.Unavailable(" ");
        emptyUnavailableName.Should().Throw<ArgumentException>();
        var emptyUnknownName = () => GitHubField.Unknown(" ");
        emptyUnknownName.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GitHubFieldOption_AvailabilityAndEvidence_Should_EnforceInvariant()
    {
        var evidence = new[] { new ReadEvidence("GraphQL", "Option returned.") };

        GitHubFieldOption.Available("option-id", "Backlog", evidence).Availability
            .Should().Be(OptionAvailability.Available);
        GitHubFieldOption.Disabled("option-id", "Done", evidence).Availability
            .Should().Be(OptionAvailability.Disabled);
        GitHubFieldOption.Unknown("option-id", "Unknown", evidence).Availability
            .Should().Be(OptionAvailability.Unknown);

        var noEvidence = () => GitHubFieldOption.Available(
            "option-id",
            "Backlog",
            []);
        noEvidence.Should().Throw<ArgumentException>();

        var nullEvidence = () => GitHubFieldOption.Available(
            "option-id",
            "Backlog",
            null!);
        nullEvidence.Should().Throw<ArgumentNullException>();

        var emptyId = () => GitHubFieldOption.Disabled(" ", "Done", evidence);
        emptyId.Should().Throw<ArgumentException>();

        var emptyName = () => GitHubFieldOption.Disabled("option-id", " ", evidence);
        emptyName.Should().Throw<ArgumentException>();

        var disabledNullEvidence = () =>
            GitHubFieldOption.Disabled("option-id", "Done", null!);
        disabledNullEvidence.Should().Throw<ArgumentNullException>();

        var unknownNullEvidence = () =>
            GitHubFieldOption.Unknown("option-id", "Unknown", null!);
        unknownNullEvidence.Should().Throw<ArgumentNullException>();

        GitHubFieldOption.Disabled("option-id", "Done", []).Evidence.Should().BeEmpty();
        GitHubFieldOption.Unknown("option-id", "Unknown", []).Evidence.Should().BeEmpty();
    }

    [Fact]
    public void GitHubFieldContext_NullArguments_Should_BeRejected()
    {
        var nullField = () => new GitHubFieldContext(
            null!,
            []);
        nullField.Should().Throw<ArgumentNullException>();

        var nullOptions = () => new GitHubFieldContext(
            GitHubField.Available("field-id", "Status"),
            null!);
        nullOptions.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void LiveValue_StateAndValue_Should_EnforceInvariant()
    {
        var evidence = new[] { new ReadEvidence("REST", "Live value read.") };
        var option = GitHubFieldOption.Available("option-id", "High", evidence);

        LiveValue<GitHubFieldOption>.Set(option, evidence).Value.Should().Be(option);
        LiveValue<GitHubFieldOption>.Unset(evidence).Value.Should().BeNull();
        LiveValue<GitHubFieldOption>.Unreadable(evidence).Value.Should().BeNull();
        LiveValue<GitHubFieldOption>.Unknown(evidence).Value.Should().BeNull();

        var setNull = () => LiveValue<GitHubFieldOption>.Set(null!, evidence);
        setNull.Should().Throw<ArgumentNullException>();

        var membership = new ProjectMembership(true, evidence);
        LiveValue<ProjectMembership>.Set(membership, evidence).Value.Should().Be(membership);
        LiveValue<ProjectMembership>.Unset(evidence).Value.Should().BeNull();

        var setNullEvidence = () =>
            LiveValue<GitHubFieldOption>.Set(option, null!);
        setNullEvidence.Should().Throw<ArgumentNullException>();

        var unsetNullEvidence = () =>
            LiveValue<GitHubFieldOption>.Unset(null!);
        unsetNullEvidence.Should().Throw<ArgumentNullException>();

        var unreadableNullEvidence = () =>
            LiveValue<GitHubFieldOption>.Unreadable(null!);
        unreadableNullEvidence.Should().Throw<ArgumentNullException>();

        var unknownNullEvidence = () =>
            LiveValue<GitHubFieldOption>.Unknown(null!);
        unknownNullEvidence.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void IGitHubReadClient_Operations_Should_MatchApprovedResultTypes()
    {
        var methods = typeof(IGitHubReadClient).GetMethods();

        AssertReadSignature<AuthenticatedIdentity>(methods,
            nameof(IGitHubReadClient.GetAuthenticatedIdentityAsync),
            typeof(CancellationToken));
        AssertReadSignature<RepositoryAccess>(methods,
            nameof(IGitHubReadClient.GetRepositoryAccessAsync),
            typeof(string), typeof(CancellationToken));
        AssertReadSignature<GitHubIssue>(methods,
            nameof(IGitHubReadClient.GetIssueAsync),
            typeof(string), typeof(int), typeof(CancellationToken));
        AssertReadSignature<IReadOnlyList<GitHubIssue>>(methods,
            nameof(IGitHubReadClient.SearchIssuesByExactMarkerAsync),
            typeof(string), typeof(string), typeof(CancellationToken));
        AssertReadSignature<GitHubEnvironment>(methods,
            nameof(IGitHubReadClient.DiscoverEnvironmentAsync),
            typeof(string), typeof(string), typeof(CancellationToken));
        AssertReadSignature<IssueProjectState>(methods,
            nameof(IGitHubReadClient.ReadIssueProjectStateAsync),
            typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertReadSignature<IReadOnlyList<GitHubIssue>>(methods,
            nameof(IGitHubReadClient.ReadSubIssuesAsync),
            typeof(string), typeof(int), typeof(CancellationToken));
        AssertReadSignature<LiveIssueState>(methods,
            nameof(IGitHubReadClient.GetLiveIssueStateAsync),
            typeof(string), typeof(int), typeof(long?), typeof(CancellationToken));
        AssertReadSignature<GitHubReadCapabilities>(methods,
            nameof(IGitHubReadClient.DiscoverReadCapabilitiesAsync),
            typeof(string), typeof(GitHubEnvironment), typeof(CancellationToken));

        methods.Should().HaveCount(9);
    }

    private static void AssertReadSignature<T>(
        MethodInfo[] methods,
        string methodName,
        params Type[] parameterTypes)
        where T : class
    {
        var method = methods.Single(candidate => candidate.Name == methodName);
        var expectedResultType = typeof(ReadResult<>).MakeGenericType(typeof(T));
        var actualParameters = method.GetParameters()
            .Select(parameter => parameter.ParameterType)
            .ToArray();

        method.ReturnType.Should().Be(typeof(Task<>).MakeGenericType(expectedResultType));
        actualParameters.Should().Equal(parameterTypes);
    }

    [Fact]
    public void IGitHubReadClient_ReadOnlyBoundary_Should_ExposeNoMutationOperations()
    {
        typeof(IGitHubReadClient).GetMethods()
            .Select(method => method.Name)
            .Should()
            .NotContain(methodName =>
                methodName.Contains("Create", StringComparison.Ordinal) ||
                methodName.Contains("Update", StringComparison.Ordinal) ||
                methodName.Contains("Delete", StringComparison.Ordinal) ||
                methodName.Contains("Add", StringComparison.Ordinal) ||
                methodName.Contains("Set", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ContractFake_Should_BeReusableAndImplementInterface()
    {
        IGitHubReadClient fake = new ContractFake();

        var identity = await fake.GetAuthenticatedIdentityAsync();
        identity.Outcome.Should().Be(ReadOutcome.Found);
        identity.Value!.Login.Should().Be("maintainer");

        var repository = await fake.GetRepositoryAccessAsync("MehdiDolati/Certus");
        repository.Outcome.Should().Be(ReadOutcome.Found);

        var issue = await fake.GetIssueAsync("MehdiDolati/Certus", 42);
        issue.Outcome.Should().Be(ReadOutcome.NotFound);
    }

    private sealed class ContractFake : IGitHubReadClient
    {
        public Task<ReadResult<AuthenticatedIdentity>> GetAuthenticatedIdentityAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<AuthenticatedIdentity>.Found(
                    new AuthenticatedIdentity(
                        "maintainer",
                        [new ReadEvidence("fake", "Authenticated identity supplied.")])));

        public Task<ReadResult<RepositoryAccess>> GetRepositoryAccessAsync(
            string repository,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<RepositoryAccess>.Found(
                    new RepositoryAccess(
                        "R_fake",
                        "MehdiDolati",
                        "Certus",
                        [new ReadEvidence("fake", "Repository access supplied.")])));

        public Task<ReadResult<GitHubIssue>> GetIssueAsync(
            string repository,
            int issueNumber,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<GitHubIssue>.NotFound($"Issue #{issueNumber} was not found."));

        public Task<ReadResult<IReadOnlyList<GitHubIssue>>> SearchIssuesByExactMarkerAsync(
            string repository,
            string exactMarker,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<IReadOnlyList<GitHubIssue>>.NotFound(
                    "No matching Issue."));

        public Task<ReadResult<GitHubEnvironment>> DiscoverEnvironmentAsync(
            string repository,
            string project,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<GitHubEnvironment>.NotFound(
                    "Project not found."));

        public Task<ReadResult<IssueProjectState>> ReadIssueProjectStateAsync(
            string projectId,
            string issueNodeId,
            string statusFieldId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<IssueProjectState>.Found(
                    new IssueProjectState(null, false, LiveValue<GitHubFieldOption>.Unknown([]))));

        public Task<ReadResult<IReadOnlyList<GitHubIssue>>> ReadSubIssuesAsync(
            string repository,
            int parentIssueNumber,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<IReadOnlyList<GitHubIssue>>.Found([]));

        public Task<ReadResult<LiveIssueState>> GetLiveIssueStateAsync(
            string repository,
            int issueNumber,
            long? nativePriorityFieldId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<LiveIssueState>.ApiFailure(
                    "Live state reads are not implemented."));

        public Task<ReadResult<GitHubReadCapabilities>> DiscoverReadCapabilitiesAsync(
            string repository,
            GitHubEnvironment environment,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                ReadResult<GitHubReadCapabilities>.Found(
                    new GitHubReadCapabilities([], [], [], [], [], [])));
    }
}
