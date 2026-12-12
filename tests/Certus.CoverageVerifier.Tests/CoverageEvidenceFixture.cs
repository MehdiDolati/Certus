using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace Certus.CoverageVerifier.Tests;

internal sealed class CoverageEvidenceFixture : IDisposable
{
    internal const string Domain = "Certus.Domain.dll";
    internal const string Application = "Certus.Application.dll";
    internal const string Infrastructure = "Certus.Infrastructure.dll";
    internal const string Document = "src/Choice.cs";
    internal const string Type = "Certus.Fixture.Choice";
    internal const string Method = "System.Int32 Certus.Fixture.Choice::Choose(System.Boolean)";
    internal const int DecisionLine = 5;
    internal const int ReturnLine = 6;
    internal const string Integration = "Integration";
    internal const string Architecture = "Architecture";

    private static readonly string[] Modules = [Domain, Application, Infrastructure];
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"certus-coverage-{Guid.NewGuid():N}");
    private readonly List<CoverageSuiteEvidence> _suites = [];

    internal CoverageEvidenceFixture()
    {
        var source = Write(Document, """
            namespace Certus.Fixture;
            internal static class Choice
            {
                internal static int Choose(bool take)
                { int value = take ? 17 : 23;
                  return value; }
            }
            """);
        var profile = Write("coverage/scoped.runsettings", File.ReadAllText(Path.Combine(RepositoryRoot(), "coverage", "scoped.runsettings")));
        // Point matching uses synthetic build bytes; ProbeInventoryTests use a real PE/PDB pair.
        var modules = Modules.ToDictionary(name => name, name => ModuleCopy("baseline", name));
        Build = new CoverageBuildEvidence(
            _root, new string('a', 40), "10.0.404", "Release", "net10.0", "6.0.4", profile,
            new Dictionary<string, string> { [Document] = source.Sha256 }, modules);
        Inventory = WriteJson("inventory.json", new JsonObject(Modules.Select(name =>
            KeyValuePair.Create<string, JsonNode?>(name, NativeModule(0, 0, 0)))));
        Ledger = WriteJson("exceptions.json", new { exceptions = Array.Empty<object>() });

        AddSuite("Domain", Domain, NativeModule(1, 1, 0));
        AddSuite("Application", Application, NativeModule(1, 1, 1));
        AddSuite("Infrastructure", Infrastructure, NativeModule(1, 1, 1));
        AddSuite(Integration, Domain, NativeModule(0, 0, 1));
        AddSuite(Architecture);
    }

    internal CoverageBuildEvidence Build { get; }
    internal CoverageArtifact Inventory { get; }
    internal CoverageArtifact Ledger { get; private set; }
    internal string ProfileContents => File.ReadAllText(Build.Profile.Path);

    internal CoverageVerificationResult Verify() =>
        ScopedCoverageVerifier.Verify(Build, Inventory, _suites, Ledger.Path);

    internal CoverageSuiteEvidence Suite(string name) => _suites.Single(suite => suite.Name == name);

    internal void ChangeSuite(string name, Func<CoverageSuiteEvidence, CoverageSuiteEvidence> change)
    {
        var index = _suites.FindIndex(suite => suite.Name == name);
        _suites[index] = change(_suites[index]);
    }

    internal JsonObject Report(string suite) => JsonNode.Parse(File.ReadAllText(Suite(suite).PrimaryCoverage!.Path))!.AsObject();

    internal void ChangeReport(string suite, Action<JsonObject> change)
    {
        var report = Report(suite);
        change(report);
        SetReportText(suite, report.ToJsonString());
    }

    internal void SetReportText(string suite, string contents) => ChangeSuite(suite, evidence =>
        evidence with { PrimaryCoverage = Write($"runs/{suite}/primary/coverage.json", contents) });

    internal void SetResults(string suite, string outcome) => ChangeSuite(suite, evidence =>
        evidence with { TestResults = Write($"runs/{suite}/suite.trx", TestRun(outcome)) });

    internal void SetExceptions(params object[] exceptions) => Ledger = WriteJson("exceptions.json", new { exceptions });

    internal object BranchException(string id, bool approved = true, string? sourceSha256 = null, bool staleOutcome = false) => new
    {
        id,
        module = Domain,
        document = Document,
        sourceSha256 = sourceSha256 ?? Build.Sources[Document],
        type = Type,
        method = Method,
        selector = new { kind = "branch", line = DecisionLine, offset = 1, endOffset = 6, path = 1, ordinal = staleOutcome ? 99 : 1 },
        category = "unreachable",
        rationale = "Synthetic reviewed case: the supported caller cannot supply the false value.",
        evidence = "Synthetic review evidence for the exact outcome in this fixture; not a production approval.",
        approval = approved ? new { reviewer = "fixture-reviewer", date = "2026-12-08", reference = "fixture-review-1" } : null
    };

    internal object LineException() => new
    {
        id = "fixture-line",
        module = Domain,
        document = Document,
        sourceSha256 = Build.Sources[Document],
        type = Type,
        method = Method,
        selector = new { kind = "line", line = DecisionLine },
        category = "unreachable",
        rationale = "Synthetic line selector used to prove branch counts are independent.",
        evidence = "Synthetic review evidence; not a production approval.",
        approval = new { reviewer = "fixture-reviewer", date = "2026-12-08", reference = "fixture-review-2" }
    };

    internal CoverageArtifact Write(string relativePath, string contents)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
        return new CoverageArtifact(path, Hash(path));
    }

    internal static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    internal static JsonObject Member(JsonObject report, string module) =>
        report[module]![Document]![Type]![Method]!.AsObject();

    internal static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Certus.slnx")))
                return directory.FullName;
        }

        throw new InvalidOperationException("Cannot locate Certus.slnx above the coverage fixture output.");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void AddSuite(string name, string? coveredModule = null, JsonObject? report = null)
    {
        var modules = coveredModule is null
            ? new Dictionary<string, CoverageModuleEvidence>()
            : new Dictionary<string, CoverageModuleEvidence> { [coveredModule] = ModuleCopy($"runs/{name}", coveredModule) };
        var primary = coveredModule is null
            ? null
            : WriteJson($"runs/{name}/primary/coverage.json", new JsonObject { [coveredModule] = report });
        _suites.Add(new CoverageSuiteEvidence(
            name, Build.Profile.Sha256, modules, modules,
            Write($"runs/{name}/suite.trx", TestRun("Passed")), primary, []));
    }

    private CoverageModuleEvidence ModuleCopy(string directory, string name) => new(
        Write($"{directory}/{name}", $"Synthetic Release image for {name}"),
        Write($"{directory}/{Path.ChangeExtension(name, ".pdb")}", $"Synthetic portable symbols for {name}"));

    private CoverageArtifact WriteJson(string path, object payload) => Write(path, JsonSerializer.Serialize(payload));

    private static JsonObject NativeModule(int returnHits, int firstBranchHits, int secondBranchHits) => new()
    {
        [Document] = new JsonObject
        {
            [Type] = new JsonObject
            {
                [Method] = new JsonObject
                {
                    ["Lines"] = new JsonObject
                    {
                        [DecisionLine.ToString()] = firstBranchHits + secondBranchHits,
                        [ReturnLine.ToString()] = returnHits
                    },
                    ["Branches"] = new JsonArray(Branch(0, 3, firstBranchHits), Branch(1, 6, secondBranchHits))
                }
            }
        }
    };

    private static JsonObject Branch(int path, int endOffset, int hits) => new()
    {
        ["Line"] = DecisionLine, ["Offset"] = 1, ["EndOffset"] = endOffset,
        ["Path"] = path, ["Ordinal"] = path, ["Hits"] = hits
    };

    private static string TestRun(string outcome)
    {
        XNamespace trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
        return new XElement(trx + "TestRun",
            new XElement(trx + "Results", new XElement(trx + "UnitTestResult", new XAttribute("outcome", outcome))),
            new XElement(trx + "ResultSummary", new XAttribute("outcome", outcome == "Failed" ? "Failed" : "Completed"),
                new XElement(trx + "Counters", new XAttribute("total", 1),
                    new XAttribute("executed", outcome == "NotExecuted" ? 0 : 1),
                    new XAttribute("passed", outcome == "Passed" ? 1 : 0),
                    new XAttribute("failed", outcome == "Failed" ? 1 : 0),
                    new XAttribute("notExecuted", outcome == "NotExecuted" ? 1 : 0)))).ToString();
    }
}
