using System.Text.Json;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Import;
using Certus.BacklogImporter.Reporting;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class ApplyGateTests
{
    private const string ReportedScopes = "gist, read:org, read:project, read:user, repo, workflow";
    private const string WriteScopes = ReportedScopes + ", project";
    private const string Repository = "FixtureOwner/fixture-repo";
    private const string ProjectTitle = "Selected Fixture Project";
    private const string ProjectId = "PVT_selected";
    private const string Prompt = "Apply the complete plan? Type 'yes' to confirm: ";
    private const string LookupFailure = "fixture permission lookup returned HTTP 503";

    [Fact]
    public async Task Apply_ReportedScopesWithRepositoryAndProjectEditAccess_Should_StopBeforePrompt()
    {
        var runner = new GateGhRunner(ReportedScopes, viewerCanUpdate: true);

        var errors = await AssertBlockedAsync(runner);

        errors.Should().Contain("scope").And.MatchRegex(@"(?<![\w:-])project(?![\w:-])");
        runner.Requests.Should().Contain(args => args.Contains("--include") && args.Contains("user"));
        runner.Requests.Should().Contain(args => args.Contains($"repos/{Repository}"));
        runner.AssertSelectedProjectRead();
    }

    [Fact]
    public async Task Apply_ClassicWriteScopeWithProjectEditDenial_Should_StopBeforePrompt()
    {
        var runner = new GateGhRunner(WriteScopes, viewerCanUpdate: false);

        var errors = await AssertBlockedAsync(runner);

        errors.Should().Contain("viewerCanUpdate");
        runner.AssertSelectedProjectRead();
    }

    [Theory]
    [InlineData("user")]
    [InlineData("repository")]
    [InlineData("project")]
    public async Task Apply_FailedRequiredRead_Should_ReportOriginalDiagnosticAndStop(string failedLookup)
    {
        var runner = new GateGhRunner(WriteScopes, viewerCanUpdate: true, failedLookup);

        var errors = await AssertBlockedAsync(runner);

        errors.Should().Contain(LookupFailure).And.NotContain("unverified");
    }

    [Theory]
    [InlineData(WriteScopes, true, "yes", 0)]
    [InlineData(WriteScopes, true, "no", 1)]
    [InlineData(null, true, "yes", 0)]
    [InlineData(WriteScopes, null, "yes", 0)]
    public async Task Apply_AllowedOrUnobservableGrants_Should_PromptBeforeConfirmedDelegate(
        string? scopes, bool? viewerCanUpdate, string response, int expectedExitCode)
    {
        using var backlog = new SyntheticBacklog();
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var runner = new GateGhRunner(scopes, viewerCanUpdate);
        var confirmations = 0;
        var applyCalls = 0;

        var result = await ApplyCommand.RunAsync(
            backlog.Args, new GitHubReadClient(runner.RunAsync), output, errors,
            () =>
            {
                confirmations++;
                output.ToString().Should().Contain("CREATE fixture-epic").And.EndWith(Prompt);
                if (scopes is null || viewerCanUpdate is null)
                {
                    output.ToString().Should().MatchRegex(@"(?im)^[^\r\n]*project[^\r\n]*unverified");
                }
                return response;
            },
            (path, repository, environment, document, _) =>
            {
                applyCalls++;
                confirmations.Should().Be(1);
                path.Should().Be(backlog.Path);
                repository.Should().Be(Repository);
                environment.ProjectId.Should().Be(ProjectId);
                document.Items.Should().ContainSingle(item => item.Id == "fixture-epic");
                return Task.FromResult(new ImportReport());
            });

        result.Should().Be(expectedExitCode, errors.ToString());
        errors.ToString().Should().BeEmpty();
        confirmations.Should().Be(1);
        applyCalls.Should().Be(expectedExitCode == 0 ? 1 : 0);
        runner.AssertSelectedProjectRead();
        runner.UnexpectedRequests.Should().BeEmpty();
        backlog.AssertUnchanged();
    }

    [Fact]
    public async Task Preview_KnownWriteDenial_Should_OnlyReadAndReportThePlan()
    {
        using var backlog = new SyntheticBacklog();
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var runner = new GateGhRunner(ReportedScopes, viewerCanUpdate: false);

        var result = await PreviewCommand.RunAsync(
            backlog.Args, new GitHubReadClient(runner.RunAsync), output, errors);

        result.Should().Be(0, errors.ToString());
        errors.ToString().Should().BeEmpty();
        output.ToString().Should().Contain("CREATE fixture-epic").And.NotContain(Prompt);
        runner.Requests.Should().NotContain(args => args.Contains("user") || args.Contains($"repos/{Repository}"));
        runner.UnexpectedRequests.Should().BeEmpty();
        backlog.AssertUnchanged();
    }

    private static async Task<string> AssertBlockedAsync(GateGhRunner runner)
    {
        using var backlog = new SyntheticBacklog();
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var confirmations = 0;
        var applyCalls = 0;

        var result = await ApplyCommand.RunAsync(
            backlog.Args, new GitHubReadClient(runner.RunAsync), output, errors,
            () =>
            {
                confirmations++;
                return "yes";
            },
            (_, _, _, _, _) =>
            {
                applyCalls++;
                return Task.FromResult(new ImportReport());
            });

        result.Should().Be(3, errors.ToString());
        output.ToString().Should().Contain("No mutations occurred").And.NotContain(Prompt);
        confirmations.Should().Be(0);
        applyCalls.Should().Be(0);
        runner.UnexpectedRequests.Should().BeEmpty();
        backlog.AssertUnchanged();
        return errors.ToString();
    }

    private sealed class SyntheticBacklog : IDisposable
    {
        private const string Yaml = """
            schema_version: 1
            product: Certus
            items:
              - id: fixture-epic
                type: Epic
                title: Synthetic Epic
                description: Used only for an offline importer test.
                priority: High
                scope: mandatory-release-1
                status: Backlog
                github:
                  issue_number: null
            """;
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("certus-apply-gate-");

        public SyntheticBacklog()
        {
            Path = System.IO.Path.Combine(_directory.FullName, "backlog.yaml");
            File.WriteAllText(Path, Yaml);
        }

        public string Path { get; }
        public string[] Args => ["--backlog", Path, "--repository", Repository, "--project", ProjectTitle];
        public void AssertUnchanged() => File.ReadAllText(Path).Should().Be(Yaml);
        public void Dispose() => _directory.Delete(recursive: true);
    }

    private sealed class GateGhRunner(string? scopes, bool? viewerCanUpdate, string? failedLookup = null)
    {
        private const string ProjectOwnersQuery = "repositoryOwner";
        public List<IReadOnlyList<string>> Requests { get; } = [];
        public List<string> UnexpectedRequests { get; } = [];

        public void AssertSelectedProjectRead()
        {
            Requests.Should().ContainSingle(args => args.Any(arg => arg.Contains(ProjectOwnersQuery)));
            Requests.Should().Contain(args =>
                args.Any(arg => arg.EndsWith("=" + ProjectId, StringComparison.Ordinal)) &&
                args.Any(arg => arg.Contains("viewerCanUpdate", StringComparison.Ordinal)));
        }

        public Task<string> RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(args);
            return Task.FromResult(Read(args));
        }

        private string Read(IReadOnlyList<string> args)
        {
            if (args.Count >= 2 && args[0] == "api" &&
                !args.Contains("--method") && !args.Contains("-X") && !args.Contains("--input"))
            {
                if (args[1] == "graphql")
                {
                    var query = args.SingleOrDefault(arg => arg.StartsWith("query=", StringComparison.Ordinal));
                    if (query is not null && query.StartsWith("query=query", StringComparison.Ordinal) &&
                        !query.Contains("mutation", StringComparison.OrdinalIgnoreCase))
                    {
                        if (query.Contains(ProjectOwnersQuery, StringComparison.Ordinal) && args.Contains("login=FixtureOwner"))
                        {
                            return $$"""
                                {
                                  "data": {
                                    "repositoryOwner": {
                                      "__typename":"User","login":"FixtureOwner",
                                      "projectsV2": {
                                        "nodes":[{"id":"PVT_other","title":"Certus"},{"id":"{{ProjectId}}","title":"{{ProjectTitle}}"}],
                                        "pageInfo":{"hasNextPage":false,"endCursor":null}
                                      }
                                    }
                                  }
                                }
                                """;
                        }
                        if (query.Contains("node(", StringComparison.Ordinal) &&
                            args.Any(arg => arg.EndsWith("=" + ProjectId, StringComparison.Ordinal)))
                        {
                            if (failedLookup == "project")
                            {
                                throw new InvalidOperationException(LookupFailure);
                            }
                            return ProjectNode(query.Contains("viewerCanUpdate", StringComparison.Ordinal));
                        }
                    }
                }
                else if (!args.Contains("-f") && !args.Contains("-F") &&
                         !args.Contains("--raw-field") && !args.Contains("--field"))
                {
                    if (args.Contains("user") && args.Contains("--include") && !args.Contains("--jq"))
                    {
                        if (failedLookup == "user")
                        {
                            throw new InvalidOperationException(LookupFailure);
                        }
                        var headers = scopes is null ? string.Empty : $"X-OAuth-Scopes: {scopes}\r\n";
                        return $"HTTP/2 200\r\n{headers}\r\n{{\"login\":\"FixtureOwner\"}}";
                    }
                    if (args.Contains($"repos/{Repository}"))
                    {
                        if (failedLookup == "repository")
                        {
                            throw new InvalidOperationException(LookupFailure);
                        }
                        return """
                            {"node_id":"R_fixture","name":"fixture-repo","owner":{"login":"FixtureOwner","type":"User"},
                             "permissions":{"push":true},"has_issues":true}
                            """;
                    }
                    if (args.Contains("user/issue-types"))
                    {
                        return """
                            [{"node_id":"IT_epic","name":"Epic","is_enabled":true},
                             {"node_id":"IT_feature","name":"Feature","is_enabled":true}]
                            """;
                    }
                    if (args.Contains("user/issue-fields"))
                    {
                        return """
                            [{"id":42,"name":"Priority","data_type":"single_select","options":[
                              {"id":1,"name":"Urgent"},{"id":2,"name":"High"},
                              {"id":3,"name":"Medium"},{"id":4,"name":"Low"}]}]
                            """;
                    }
                    if (args.Contains($"repos/{Repository}/issues?state=all&per_page=100"))
                    {
                        return "[]";
                    }
                }
            }

            var request = string.Join(" ", args);
            UnexpectedRequests.Add(request);
            throw new InvalidOperationException($"Unexpected gh request: {request}");
        }

        private string ProjectNode(bool viewerRequested)
        {
            var node = new Dictionary<string, object>
            {
                ["id"] = ProjectId,
                ["__typename"] = "ProjectV2",
                ["fields"] = new
                {
                    nodes = new[]
                    {
                        new
                        {
                            id = "PVTF_status",
                            name = "Status",
                            options = new[] { "Backlog", "Ready", "In Progress", "In Review", "Done", "Canceled" }
                                .Select((name, index) => new { id = $"option-{index}", name })
                        }
                    },
                    pageInfo = new { hasNextPage = false, endCursor = (string?)null }
                }
            };
            if (viewerRequested && viewerCanUpdate is bool canUpdate)
            {
                node["viewerCanUpdate"] = canUpdate;
            }
            return JsonSerializer.Serialize(new { data = new { node } });
        }
    }
}
