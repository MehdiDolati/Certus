using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace Certus.CoverageVerifier;

internal static class ScopedCoverageVerifier
{
    private static readonly (string Name, string? Companion)[] RequiredSuites =
    [
        ("Domain", "Certus.Domain.dll"),
        ("Application", "Certus.Application.dll"),
        ("Infrastructure", "Certus.Infrastructure.dll"),
        ("Integration", null),
        ("Architecture", null)
    ];

    internal static IReadOnlyList<string> Modules { get; } = RequiredSuites.Take(3).Select(suite => suite.Companion!).ToArray();

    internal static CoverageVerificationResult Verify(CoverageBuildEvidence build, CoverageArtifact inventory,
        IReadOnlyList<CoverageSuiteEvidence> suites, string exceptionLedgerPath)
    {
        ValidateBuild(build);
        CheckArtifact(inventory, "zero-hit inventory");
        var points = NativeCoverage.Parse(File.ReadAllText(inventory.Path), build.SourceRoot);
        if (!Modules.ToHashSet(StringComparer.Ordinal).SetEquals(points.Keys))
            throw new InvalidDataException("The independent inventory does not contain exactly the three scoped modules.");
        foreach (var (module, layer) in points)
        {
            if (layer.Count == 0 || layer.Values.Any(hits => hits != 0))
                throw new InvalidDataException($"Missing or nonzero inventory points for {module}.");
            if (layer.Keys.Any(point => !build.Sources.ContainsKey(point.Document)))
                throw new InvalidDataException($"The inventory for {module} has a source document outside the verified snapshot.");
        }

        if (suites.Count != RequiredSuites.Length || !suites.Select(suite => suite.Name).SequenceEqual(RequiredSuites.Select(suite => suite.Name)))
            throw new InvalidDataException("Required suite evidence must be ordered: Domain, Application, Infrastructure, Integration, Architecture.");

        var covered = new HashSet<CoveragePoint>();
        var primaryPaths = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        for (var index = 0; index < suites.Count; index++)
        {
            var suite = suites[index];
            if (!SameHash(suite.ProfileSha256, build.Profile.Sha256))
                throw new InvalidDataException($"Collection profile changed for {suite.Name}.");
            if (!suite.Before.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(suite.After.Keys))
                throw new InvalidDataException($"Scoped assembly copies changed during {suite.Name}.");
            ValidateCopies(suite.Before, build.Modules, $"before {suite.Name}");
            ValidateCopies(suite.After, build.Modules, $"after {suite.Name}");
            CheckArtifact(suite.TestResults, $"{suite.Name} TRX");
            if (!primaryPaths.Add(Path.GetFullPath(suite.TestResults.Path)))
                throw new InvalidDataException($"Test results were reused for {suite.Name}.");
            ValidateTests(suite);

            if (suite.Name == "Architecture")
            {
                if (suite.PrimaryCoverage is not null || suite.AttachmentCopies.Count != 0)
                    throw new InvalidDataException("Architecture supplies rule tests, not another coverage attachment.");
                continue;
            }

            var primary = suite.PrimaryCoverage ?? throw new InvalidDataException($"Missing primary coverage JSON for {suite.Name}.");
            CheckArtifact(primary, $"{suite.Name} primary coverage JSON");
            if (!primaryPaths.Add(Path.GetFullPath(primary.Path)))
                throw new InvalidDataException($"The primary coverage attachment was reused for {suite.Name}.");
            foreach (var copy in suite.AttachmentCopies)
            {
                CheckArtifact(copy, $"{suite.Name} attachment copy");
                if (!primaryPaths.Add(Path.GetFullPath(copy.Path)) || !SameHash(copy.Sha256, primary.Sha256))
                    throw new InvalidDataException($"Ambiguous coverage attachment for {suite.Name}: {copy.Path}.");
            }

            var report = NativeCoverage.Parse(File.ReadAllText(primary.Path), build.SourceRoot);
            if (RequiredSuites[index].Companion is { } companion && !report.ContainsKey(companion))
                throw new InvalidDataException($"{suite.Name} is missing its companion module {companion}.");
            if (report.Count == 0)
                throw new InvalidDataException($"{suite.Name} has an empty scoped coverage report.");
            foreach (var (module, layer) in report)
            {
                if (!points.TryGetValue(module, out var expected) || !suite.Before.ContainsKey(module))
                    throw new InvalidDataException($"Unverified coverage report module {module} in {suite.Name}.");
                if (expected.Count != layer.Count || layer.Keys.Any(point => !expected.ContainsKey(point)))
                {
                    var firstDifference = expected.Keys.Except(layer.Keys).Concat(layer.Keys.Except(expected.Keys)).First();
                    throw new InvalidDataException($"{suite.Name} has an inconsistent point set for {module}: {firstDifference}.");
                }
                covered.UnionWith(layer.Where(pair => pair.Value > 0).Select(pair => pair.Key));
            }
        }

        var (excluded, approvals) = CoverageExceptions.Resolve(exceptionLedgerPath, build.Sources, points);
        var layers = new Dictionary<string, CoverageLayerResult>(StringComparer.Ordinal);
        foreach (var module in Modules)
        {
            var all = points[module].Keys;
            var adjusted = all.Where(point => !excluded.Contains(point)).ToArray();
            CoverageCount Count(IEnumerable<CoveragePoint> set, bool branches)
            {
                var selected = set.Where(point => (point.Branch is not null) == branches).ToArray();
                return new CoverageCount(selected.Count(covered.Contains), selected.Length);
            }

            layers.Add(module, new CoverageLayerResult(Count(all, false), Count(all, true), Count(adjusted, false), Count(adjusted, true),
                adjusted.Where(point => !covered.Contains(point)).OrderBy(point => point.Document, StringComparer.Ordinal)
                    .ThenBy(point => point.Line).ThenBy(point => point.Method, StringComparer.Ordinal)
                    .ThenBy(point => point.Branch?.Ordinal).ToArray()));
        }
        var passed = layers.Values.All(layer => Complete(layer.AdjustedLines) && Complete(layer.AdjustedBranches));
        return new CoverageVerificationResult(passed, layers, approvals, suites.Select(suite => suite.Name).ToArray());
    }

    private static bool Complete(CoverageCount count) => count.Total > 0 && count.Hits == count.Total;

    internal static void ValidateBuild(CoverageBuildEvidence build)
    {
        if (build.Configuration != "Release" || build.Framework != "net10.0" || build.CollectorVersion != "6.0.4" ||
            !Version.TryParse(build.SdkVersion, out var sdk) || sdk.Major < 10 || build.Revision.Length is not (40 or 64) ||
            !build.Revision.All(Uri.IsHexDigit))
            throw new InvalidDataException("Expected one captured Release/net10.0 build with Coverlet 6.0.4 and a source revision.");
        if (!Path.IsPathFullyQualified(build.SourceRoot) || !Directory.Exists(build.SourceRoot) || build.Sources.Count == 0 ||
            !Modules.ToHashSet(StringComparer.Ordinal).SetEquals(build.Modules.Keys))
            throw new InvalidDataException("Missing verified source snapshot or scoped build artifacts.");
        ValidateCopies(build.Modules, build.Modules, "baseline build");
        CheckArtifact(build.Profile, "coverage profile");
        PinnedCoverlet.ValidateScopedProfile(build.Profile.Path, Modules);
        foreach (var (relative, hash) in build.Sources)
            CheckArtifact(new CoverageArtifact(SourcePath.Absolute(build.SourceRoot, relative), hash), $"source snapshot for {relative}");
    }

    private static void ValidateCopies(IReadOnlyDictionary<string, CoverageModuleEvidence> copies,
        IReadOnlyDictionary<string, CoverageModuleEvidence> baseline, string context)
    {
        foreach (var (module, copy) in copies)
        {
            var symbols = Path.ChangeExtension(module, ".pdb");
            if (!baseline.TryGetValue(module, out var original) || !SameHash(copy.Dll.Sha256, original.Dll.Sha256) ||
                Path.GetFileName(copy.Dll.Path) != module)
                throw new InvalidDataException($"DLL does not match {module} {context}.");
            if (!SameHash(copy.Pdb.Sha256, original.Pdb.Sha256) || Path.GetFileName(copy.Pdb.Path) != symbols)
                throw new InvalidDataException($"PDB does not match {symbols} {context}.");
            CheckArtifact(copy.Dll, $"{module} {context}");
            CheckArtifact(copy.Pdb, $"{symbols} {context}");
        }
    }

    internal static string Hash(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file));
    }

    internal static bool SameHash(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    internal static void CheckArtifact(CoverageArtifact artifact, string context)
    {
        if (!Path.IsPathFullyQualified(artifact.Path) || !File.Exists(artifact.Path) || !SameHash(artifact.Sha256, Hash(artifact.Path)))
            throw new InvalidDataException($"Missing or changed {context}: {artifact.Path}.");
    }

    private static void ValidateTests(CoverageSuiteEvidence suite)
    {
        XNamespace trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
        try
        {
            using var reader = XmlReader.Create(suite.TestResults.Path);
            var result = XDocument.Load(reader).Element(trx + "TestRun");
            var tests = result?.Element(trx + "Results")?.Elements(trx + "UnitTestResult").ToArray();
            var summary = result?.Element(trx + "ResultSummary");
            var counters = summary?.Element(trx + "Counters");
            if (tests is not { Length: > 0 } || tests.Any(test => (string?)test.Attribute("outcome") != "Passed") ||
                (string?)summary?.Attribute("outcome") is not ("Completed" or "Passed") ||
                (int?)counters?.Attribute("total") != tests.Length || (int?)counters?.Attribute("executed") != tests.Length ||
                (int?)counters?.Attribute("passed") != tests.Length || (int?)counters?.Attribute("failed") != 0 ||
                (int?)counters?.Attribute("notExecuted") != 0)
                throw new InvalidDataException($"{suite.Name} must have nonempty passing test evidence without failed or skipped checks.");
        }
        catch (Exception error) when (error is XmlException or FormatException or OverflowException)
        {
            throw new InvalidDataException($"Malformed test results for {suite.Name}: {error.Message}", error);
        }
    }
}
