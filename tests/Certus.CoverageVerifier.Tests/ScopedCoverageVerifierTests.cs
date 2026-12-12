using System.Text.Json.Nodes;
using static Certus.CoverageVerifier.Tests.CoverageEvidenceFixture;

namespace Certus.CoverageVerifier.Tests;

public class ScopedCoverageVerifierTests
{
    [Fact]
    public void Verify_ComplementaryHitsOnTheSameLine_Should_PassAllThreeLayers()
    {
        using var evidence = new CoverageEvidenceFixture();

        var result = evidence.Verify();

        Assert.True(result.Passed);
        Assert.Equal(3, result.Layers.Count);
        Assert.All(result.Layers.Values, layer =>
        {
            Assert.Equal((2, 2), (layer.RawLines.Hits, layer.RawLines.Total));
            Assert.Equal((2, 2), (layer.RawBranches.Hits, layer.RawBranches.Total));
            Assert.Equal(layer.RawLines, layer.AdjustedLines);
            Assert.Equal(layer.RawBranches, layer.AdjustedBranches);
            Assert.Empty(layer.Uncovered);
        });
        Assert.Empty(result.AppliedExceptions);
    }

    [Fact]
    public void Verify_SuitesHitOnlyTheSameBranch_Should_FailDespiteFullLineCoverage()
    {
        using var evidence = new CoverageEvidenceFixture();
        LeaveSecondOutcomeUncovered(evidence);

        var result = evidence.Verify();

        Assert.False(result.Passed);
        var domain = result.Layers[Domain];
        Assert.Equal((2, 2), (domain.RawLines.Hits, domain.RawLines.Total));
        Assert.Equal((1, 2), (domain.AdjustedBranches.Hits, domain.AdjustedBranches.Total));
        var missed = Assert.Single(domain.Uncovered);
        Assert.Equal(DecisionLine, missed.Line);
        Assert.NotNull(missed.Branch);
        Assert.Equal((1, 6, 1, 1), (missed.Branch.Offset, missed.Branch.EndOffset, missed.Branch.Path, missed.Branch.Ordinal));
    }

    [Theory]
    [InlineData("Line", 6)]
    [InlineData("Offset", 9)]
    [InlineData("EndOffset", 9)]
    [InlineData("Path", 2)]
    [InlineData("Ordinal", 2)]
    public void Verify_OneBranchCoordinateDiffers_Should_RejectInsteadOfMerging(string coordinate, int replacement)
    {
        using var evidence = new CoverageEvidenceFixture();
        evidence.ChangeReport(Integration, report => Branches(report, Domain)[1]![coordinate] = replacement);

        Reject(evidence, "point");
    }

    [Theory]
    [InlineData("line")]
    [InlineData("branch")]
    public void Verify_AllDomainReportsOmitTheSamePoint_Should_RejectAgainstIndependentInventory(string omitted)
    {
        using var evidence = new CoverageEvidenceFixture();
        foreach (var suite in new[] { "Domain", Integration })
        {
            evidence.ChangeReport(suite, report =>
            {
                if (omitted == "line")
                    Member(report, Domain)["Lines"]!.AsObject().Remove(ReturnLine.ToString());
                else
                    Branches(report, Domain).RemoveAt(1);
            });
        }

        Reject(evidence, "point");
    }

    [Fact]
    public void Verify_MissingCompanionModule_Should_RejectEvenWhenIntegrationContainsIt()
    {
        using var evidence = new CoverageEvidenceFixture();
        evidence.ChangeReport("Domain", report => report.Remove(Domain));

        Reject(evidence, Domain);
    }

    [Fact]
    public void Verify_ByteIdenticalAttachmentMirror_Should_CountTheSuiteOnce()
    {
        using var evidence = new CoverageEvidenceFixture();
        var primary = evidence.Suite("Domain").PrimaryCoverage!;
        var mirror = evidence.Write("runs/Domain/trx-mirror/coverage.json", File.ReadAllText(primary.Path));
        evidence.ChangeSuite("Domain", suite => suite with { AttachmentCopies = [mirror] });

        var result = evidence.Verify();

        Assert.True(result.Passed);
        Assert.Equal(5, result.Suites.Count);
        Assert.Equal(1, result.Suites.Count(suite => suite == "Domain"));
        Assert.Equal((2, 2), (result.Layers[Domain].RawBranches.Hits, result.Layers[Domain].RawBranches.Total));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Verify_AmbiguousAttachmentsOrMissingPrimary_Should_RejectEvenWithKnownMirror(bool missingPrimary)
    {
        using var evidence = new CoverageEvidenceFixture();
        var primary = evidence.Suite("Domain").PrimaryCoverage!;
        var mirror = evidence.Write("runs/Domain/trx-mirror/coverage.json",
            File.ReadAllText(primary.Path) + (missingPrimary ? "" : " "));
        evidence.ChangeSuite("Domain", suite => suite with
        {
            PrimaryCoverage = missingPrimary ? null : primary,
            AttachmentCopies = [mirror]
        });

        Reject(evidence, missingPrimary ? "primary" : "attachment");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Verify_AChangedSuiteBinaryOrSymbols_Should_RejectBeforeOrAfterTestRun(bool symbols, bool afterRun)
    {
        using var evidence = new CoverageEvidenceFixture();
        var original = evidence.Suite("Domain").Before[Domain];
        var changed = evidence.Write(symbols ? "drift/Certus.Domain.pdb" : "drift/Certus.Domain.dll", "different build");
        var artifacts = new Dictionary<string, CoverageModuleEvidence>
        {
            [Domain] = symbols ? original with { Pdb = changed } : original with { Dll = changed }
        };
        evidence.ChangeSuite("Domain", suite => afterRun ? suite with { After = artifacts } : suite with { Before = artifacts });

        Reject(evidence, symbols ? ".pdb" : ".dll");
    }

    [Fact]
    public void Verify_AChangedCollectionProfile_Should_RejectOtherwiseMatchingPoints()
    {
        using var evidence = new CoverageEvidenceFixture();
        var changed = evidence.Write("drift/scoped.runsettings", evidence.ProfileContents.Replace("json,cobertura", "json"));
        evidence.ChangeSuite(Integration, suite => suite with { ProfileSha256 = changed.Sha256 });

        Reject(evidence, "profile");
    }

    [Fact]
    public void Verify_SourceChangedAfterCapture_Should_RejectOtherwiseMatchingPoints()
    {
        using var evidence = new CoverageEvidenceFixture();
        evidence.Write(Document, "// changed since the verified build");

        Reject(evidence, "source");
    }

    [Theory]
    [InlineData("{\"Certus.Domain.dll\":")]
    [InlineData("{\"Certus.Domain.dll\":{},\"Certus.Domain.dll\":{}}")]
    public void Verify_TruncatedJsonOrDuplicateProperties_Should_Reject(string malformed)
    {
        using var evidence = new CoverageEvidenceFixture();
        evidence.SetReportText("Domain", malformed);

        Reject(evidence, "JSON");
    }

    [Fact]
    public void Verify_DocumentAliasesNormalizeToTheSamePath_Should_Reject()
    {
        using var evidence = new CoverageEvidenceFixture();
        evidence.ChangeReport("Domain", report =>
            report[Domain]![Document.Replace('/', '\\')] = report[Domain]![Document]!.DeepClone());

        Reject(evidence, "collision");
    }

    [Theory]
    [InlineData("NotExecuted")]
    [InlineData("Failed")]
    public void Verify_ArchitectureRulesDidNotAllPass_Should_RejectOtherwiseCompleteCoverage(string outcome)
    {
        using var evidence = new CoverageEvidenceFixture();
        evidence.SetResults(Architecture, outcome);

        Reject(evidence, Architecture);
    }

    [Fact]
    public void Verify_ExactApprovedBranchException_Should_AdjustOnlyTheReviewedOutcome()
    {
        using var evidence = new CoverageEvidenceFixture();
        LeaveSecondOutcomeUncovered(evidence);
        evidence.SetExceptions(evidence.BranchException("reviewed-false-outcome"));

        var result = evidence.Verify();

        Assert.True(result.Passed);
        var domain = result.Layers[Domain];
        Assert.Equal((1, 2), (domain.RawBranches.Hits, domain.RawBranches.Total));
        Assert.Equal((1, 1), (domain.AdjustedBranches.Hits, domain.AdjustedBranches.Total));
        Assert.Equal(domain.RawLines, domain.AdjustedLines);
        Assert.Equal("reviewed-false-outcome", Assert.Single(result.AppliedExceptions));
    }

    [Fact]
    public void Verify_ApprovedLineException_Should_NotRemoveBranchesOnThatLine()
    {
        using var evidence = new CoverageEvidenceFixture();
        LeaveSecondOutcomeUncovered(evidence);
        evidence.SetExceptions(evidence.LineException());

        var result = evidence.Verify();

        Assert.False(result.Passed);
        var domain = result.Layers[Domain];
        Assert.Equal((1, 1), (domain.AdjustedLines.Hits, domain.AdjustedLines.Total));
        Assert.Equal((1, 2), (domain.AdjustedBranches.Hits, domain.AdjustedBranches.Total));
    }

    [Theory]
    [InlineData("unapproved", "approval")]
    [InlineData("source", "fingerprint")]
    [InlineData("branch", "selector")]
    [InlineData("overlap", "overlap")]
    public void Verify_UnapprovedStaleOrOverlappingExceptions_Should_Reject(string problem, string diagnostic)
    {
        using var evidence = new CoverageEvidenceFixture();
        LeaveSecondOutcomeUncovered(evidence);
        switch (problem)
        {
            case "overlap":
                evidence.SetExceptions(evidence.BranchException("first"), evidence.BranchException("second"));
                break;
            default:
                evidence.SetExceptions(evidence.BranchException("reviewed-false-outcome",
                    approved: problem != "unapproved",
                    sourceSha256: problem == "source" ? new string('F', 64) : null,
                    staleOutcome: problem == "branch"));
                break;
        }

        Reject(evidence, diagnostic);
    }

    private static void Reject(CoverageEvidenceFixture evidence, string diagnostic) =>
        Assert.Contains(diagnostic, Assert.Throws<InvalidDataException>(() => evidence.Verify()).Message, StringComparison.OrdinalIgnoreCase);

    private static JsonArray Branches(JsonObject report, string module) => Member(report, module)["Branches"]!.AsArray();

    private static void LeaveSecondOutcomeUncovered(CoverageEvidenceFixture evidence) =>
        evidence.ChangeReport(Integration, report =>
        {
            Branches(report, Domain)[0]!["Hits"] = 1;
            Branches(report, Domain)[1]!["Hits"] = 0;
        });
}
