using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using Certus.CoverageVerifier.Tests.Fixtures;
using Xunit.Abstractions;

namespace Certus.CoverageVerifier.Tests;

public class ProbeInventoryTests(ITestOutputHelper output)
{
    private static readonly string Root = CoverageEvidenceFixture.RepositoryRoot();
    private static readonly string SubjectDll = typeof(BranchCases).Assembly.Location;
    private static readonly string SubjectPdb = Path.ChangeExtension(SubjectDll, ".pdb");
    private static readonly string Module = Path.GetFileName(SubjectDll);

    [Fact]
    public void Create_OptimizedPortablePdb_Should_EmitExactZeroHitCoordinatesWithoutChangingArtifacts()
    {
        using var fixture = new ProbeRun();
        var before = (CoverageEvidenceFixture.Hash(SubjectDll), CoverageEvidenceFixture.Hash(SubjectPdb));

        var inventory = fixture.Inventory();

        var direct = Method(inventory, "::Choose(");
        var line = SourceLine("public static int Choose(bool take)");
        Assert.Equal(0, direct["Lines"]![line.ToString()]!.GetValue<int>());
        var conditional = Branches(direct).Select(BranchKey).OrderBy(branch => branch.Path);
        Assert.Equal(new[] { (line, 1, 3, 0, 0), (line, 1, 6, 1, 1) }, conditional);

        var select = Method(inventory, "::Select(");
        var switchOutcomes = Assert.Single(Branches(select).GroupBy(branch => branch["Offset"]!.GetValue<int>()), group => group.Count() == 6);
        Assert.Equal(Enumerable.Range(0, 6), switchOutcomes.Select(branch => branch["Path"]!.GetValue<int>()).Order());
        Assert.True(switchOutcomes.Select(branch => branch["EndOffset"]!.GetValue<int>()).Distinct().Count() < 6);

        var lowered = Method(inventory, "::MoveNext(");
        var authored = SourceLine("return take ? 29 : 31;");
        Assert.Equal(0, lowered["Lines"]![authored.ToString()]!.GetValue<int>());
        Assert.Equal(2, Branches(lowered).Count(branch => branch["Line"]!.GetValue<int>() == authored));
        Assert.All(Members(inventory), member =>
        {
            Assert.All(member.Value["Lines"]!.AsObject(), pair => Assert.Equal(0, pair.Value!.GetValue<int>()));
            Assert.All(Branches(member.Value), branch => Assert.Equal(0, branch["Hits"]!.GetValue<int>()));
        });
        Assert.Equal(before, (CoverageEvidenceFixture.Hash(SubjectDll), CoverageEvidenceFixture.Hash(SubjectPdb)));
    }

    [Theory]
    [InlineData("line")]
    [InlineData("branch")]
    public async Task Audit_AnAuthoredPointIsMissing_Should_Reject(string missing)
    {
        using var fixture = new ProbeRun();
        var inventory = await CollectZeroedReportAsync(fixture);
        var member = Method(inventory, "::Choose(");
        if (missing == "line")
            Assert.True(member["Lines"]!.AsObject().Remove(SourceLine("public static int Choose(bool take)").ToString()));
        else
            member["Branches"]!.AsArray().RemoveAt(1);

        var error = Assert.Throws<InvalidDataException>(() =>
            ProbeInventory.Audit(SubjectDll, SubjectPdb, Root, inventory.ToJsonString()));

        Assert.Contains("Choose", error.Message, StringComparison.Ordinal);
        Assert.Contains(missing, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Audit_PdbFromADifferentAssembly_Should_RejectThePeAndPdbPair()
    {
        using var fixture = new ProbeRun();
        var inventory = await CollectZeroedReportAsync(fixture);
        var mismatchedPdb = Path.ChangeExtension(typeof(ProbeInventoryTests).Assembly.Location, ".pdb");

        var error = Assert.Throws<InvalidDataException>(() =>
            ProbeInventory.Audit(SubjectDll, mismatchedPdb, Root, inventory.ToJsonString()));

        Assert.Contains("PDB", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_SameBuildAndProfileAsNativeCollection_Should_ProduceTheSamePointSet()
    {
        using var fixture = new ProbeRun();
        var collected = await fixture.CollectAsync(output);

        var inventory = fixture.Inventory();

        Assert.Contains(Branches(Method(collected, "::Choose(")), branch => branch["Hits"]!.GetValue<int>() > 0);
        Assert.Equal(PointKeys(inventory), PointKeys(collected));
    }

    private async Task<JsonObject> CollectZeroedReportAsync(ProbeRun fixture)
    {
        var report = await fixture.CollectAsync(output);
        foreach (var member in Members(report))
        {
            var lines = member.Value["Lines"]!.AsObject();
            foreach (var line in lines.Select(pair => pair.Key).ToArray())
                lines[line] = 0;
            foreach (var branch in Branches(member.Value))
                branch["Hits"] = 0;
        }
        return report;
    }

    [Fact]
    public async Task CollectProbeHits_SyntheticInputs_Should_ExerciseTheSubject()
    {
        Assert.Equal(17, BranchCases.Choose(true));
        Assert.Equal(23, BranchCases.Choose(false));
        Assert.Equal(10, BranchCases.Select(1));
        Assert.Equal(-1, BranchCases.Select(-1));
        Assert.Equal(29, await BranchCases.ChooseAsync(true));
    }

    private static int SourceLine(string token)
    {
        var source = Path.Combine(Root, "tests", "Certus.CoverageVerifier.Tests", "Fixtures", "ProbeSubject", "BranchCases.cs");
        return File.ReadLines(source).Select((text, index) => (text, number: index + 1))
            .Single(line => line.text.Contains(token, StringComparison.Ordinal)).number;
    }

    private static JsonObject Method(JsonObject report, string signature) =>
        Members(report).Single(member => member.Method.Contains(signature, StringComparison.Ordinal)).Value;

    private static IEnumerable<JsonObject> Branches(JsonObject member) => member["Branches"]!.AsArray().Select(branch => branch!.AsObject());

    private static (int Line, int Offset, int EndOffset, int Path, int Ordinal) BranchKey(JsonObject branch) => (
        branch["Line"]!.GetValue<int>(), branch["Offset"]!.GetValue<int>(), branch["EndOffset"]!.GetValue<int>(),
        branch["Path"]!.GetValue<int>(), branch["Ordinal"]!.GetValue<int>());

    private static IEnumerable<(string Document, string Type, string Method, JsonObject Value)> Members(JsonObject report)
    {
        Assert.True(report.TryGetPropertyValue(Module, out var module), $"Missing module {Module}.");
        foreach (var document in module!.AsObject())
        foreach (var type in document.Value!.AsObject())
        foreach (var method in type.Value!.AsObject())
            yield return (document.Key, type.Key, method.Key, method.Value!.AsObject());
    }

    private static string[] PointKeys(JsonObject report) => Members(report).SelectMany(member =>
    {
        var document = Path.IsPathRooted(member.Document) ? Path.GetRelativePath(Root, member.Document) : member.Document;
        var prefix = $"{document.Replace('\\', '/')}|{member.Type}|{member.Method}|";
        return member.Value["Lines"]!.AsObject().Select(line => $"{prefix}line|{line.Key}")
            .Concat(Branches(member.Value).Select(branch =>
                $"{prefix}branch|{branch["Line"]}|{branch["Offset"]}|{branch["EndOffset"]}|{branch["Path"]}|{branch["Ordinal"]}"));
    }).Order(StringComparer.Ordinal).ToArray();

    private sealed class ProbeRun : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("certus-probes-");
        private readonly string _profile;

        internal ProbeRun()
        {
            _profile = Path.Combine(_root.FullName, "probe.runsettings");
            var profile = File.ReadAllText(Path.Combine(Root, "coverage", "scoped.runsettings"));
            File.WriteAllText(_profile, profile.Replace(
                "[Certus.Domain]*,[Certus.Application]*,[Certus.Infrastructure]*", "[ProbeSubject]*", StringComparison.Ordinal));
        }

        internal JsonObject Inventory() => JsonNode.Parse(ProbeInventory.Create(SubjectDll, SubjectPdb, Root, _profile))!.AsObject();

        internal async Task<JsonObject> CollectAsync(ITestOutputHelper testOutput)
        {
            var bin = _root.CreateSubdirectory("test-host").FullName;
            foreach (var source in Directory.EnumerateFiles(AppContext.BaseDirectory, "*", SearchOption.AllDirectories))
            {
                var destination = Path.Combine(bin, Path.GetRelativePath(AppContext.BaseDirectory, source));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(source, destination);
            }

            var results = _root.CreateSubdirectory("results").FullName;
            var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            var start = new ProcessStartInfo(string.IsNullOrWhiteSpace(host) ? "dotnet" : host)
            {
                WorkingDirectory = Root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            var collectorPackage = typeof(ProbeInventoryTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "CoverletCollectorPath").Value;
            Assert.False(string.IsNullOrWhiteSpace(collectorPackage));
            var collector = Path.Combine(collectorPackage, "build", "netstandard2.0");
            Assert.True(File.Exists(Path.Combine(collector, "coverlet.collector.dll")), $"No Coverlet collector at {collector}.");
            foreach (var argument in new[]
            {
                "vstest", Path.Combine(bin, "Certus.CoverageVerifier.Tests.dll"), $"--TestAdapterPath:{collector}",
                $"--Settings:{_profile}", $"--ResultsDirectory:{results}", "--Collect:XPlat Code Coverage",
                $"--TestCaseFilter:FullyQualifiedName={typeof(ProbeInventoryTests).FullName}.{nameof(CollectProbeHits_SyntheticInputs_Should_ExerciseTheSubject)}"
            })
                start.ArgumentList.Add(argument);

            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the disposable Coverlet test host.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            try
            {
                await process.WaitForExitAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                throw new TimeoutException("The disposable Coverlet test host did not finish.");
            }

            var log = $"{await stdout}\n{await stderr}";
            testOutput.WriteLine(log);
            Assert.True(process.ExitCode == 0, log);
            var primary = Assert.Single(Directory.EnumerateFiles(results, "coverage.json", SearchOption.AllDirectories));
            return JsonNode.Parse(File.ReadAllText(primary))!.AsObject();
        }

        public void Dispose() => _root.Delete(recursive: true);
    }
}
