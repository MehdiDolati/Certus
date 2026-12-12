namespace Certus.CoverageVerifier;

internal sealed record CoverageArtifact(string Path, string Sha256);
internal sealed record CoverageModuleEvidence(CoverageArtifact Dll, CoverageArtifact Pdb);

internal sealed record CoverageBuildEvidence(
    string SourceRoot,
    string Revision,
    string SdkVersion,
    string Configuration,
    string Framework,
    string CollectorVersion,
    CoverageArtifact Profile,
    IReadOnlyDictionary<string, string> Sources,
    IReadOnlyDictionary<string, CoverageModuleEvidence> Modules);

internal sealed record CoverageSuiteEvidence(
    string Name,
    string ProfileSha256,
    IReadOnlyDictionary<string, CoverageModuleEvidence> Before,
    IReadOnlyDictionary<string, CoverageModuleEvidence> After,
    CoverageArtifact TestResults,
    CoverageArtifact? PrimaryCoverage,
    IReadOnlyList<CoverageArtifact> AttachmentCopies);

internal sealed record CoverageManifest(
    CoverageBuildEvidence Build,
    CoverageArtifact Inventory,
    CoverageArtifact Exceptions,
    IReadOnlyList<CoverageSuiteEvidence> Suites);

internal sealed record CoverageCount(int Hits, int Total);

internal sealed record CoverageLayerResult(
    CoverageCount RawLines,
    CoverageCount RawBranches,
    CoverageCount AdjustedLines,
    CoverageCount AdjustedBranches,
    IReadOnlyList<CoveragePoint> Uncovered);

internal sealed record CoverageVerificationResult(
    bool Passed,
    IReadOnlyDictionary<string, CoverageLayerResult> Layers,
    IReadOnlyList<string> AppliedExceptions,
    IReadOnlyList<string> Suites);
