# Scoped Coverage Verification Contract — T023

**Status**: Proposed tooling for [Constitution v2.0.0, Principle IV](../../../.specify/memory/constitution.md#iv-test-first-and-scoped-100-coverage-non-negotiable). This contract is not an implemented or passing gate.

## Scope and proposed entry points

The verification gate measures `Certus.Domain.dll`, `Certus.Application.dll`, and
`Certus.Infrastructure.dll`. It does not change the [Dashboard contract](./dashboard-research-questions.md)
or the Research data model.

| Planned artifact | Responsibility |
|---|---|
| `coverage/scoped.runsettings` | Collect native Coverlet JSON and human-readable Cobertura from the three production modules. |
| `tools/coverage/Invoke-ScopedCoverage.ps1 -ResultsDirectory <new-path>` | Capture the existing Release build, generate its full-scope inventory, execute the existing CI-order suites without rebuilding, and invoke verification. |
| `tools/Certus.CoverageVerifier/` | .NET 10 inventory and verification CLI. Verify a manifest and approved exceptions, and emit a decision and measurements. |
| `coverage/scoped-exceptions.json` | Version-controlled approved exceptions, initially empty. Candidate exceptions are not gate inputs. |

The workflow uses the existing pinned Coverlet 6.0.4 collector. Its scoped profile uses
`Format=json,cobertura`, `Include=[Certus.Domain]*,[Certus.Application]*,[Certus.Infrastructure]*`,
`ExcludeAssembliesWithoutSources=None`, and false values for `IncludeTestAssembly`, `SkipAutoProps`,
and `UseSourceLink`. It does not use file, type, or generated-code exclusions or `MergeWith`.
Audit the collector's implicit exclusion attributes and compiler-plumbing omissions; dropping
an authored point from raw collection is not approving an exception.

## Evidence inputs and build identity

The runner records one manifest for a single Release/net10.0 build. It identifies the repository
revision and measured production source snapshot (including working-tree changes), SDK and
collector versions, collection settings fingerprint, and SHA-256 hashes of the scoped production
DLLs and matching portable PDBs. Verify the original copies in each contributing suite before
and after collection; do not confuse temporary instrumented copies with baseline artifacts.

- A full-scope **zero-hit point inventory** is generated independently of the test reports from
  disposable copies of the same binaries and symbols. Prove the pinned Coverlet preparation
  adapter against known fixtures before using it. Audit the matching PE/PDB metadata for omitted
  scoped executable locations and authored outcomes. If the inventory or audit cannot account
  for them, fail verification rather than shrink the denominator.
- Record the four required primary `coverage.json` attachments (Domain, Application,
  Infrastructure, Integration), their hashes, and the corresponding test results. A byte-identical
  TRX mirror may be ignored. Missing, truncated, stale, or ambiguous inputs are not coverage.
- Require the scoped module in its companion suite and the full inventory in any report that
  includes that module. A non-companion suite need not load every module. Require successful,
  nonempty results from the five ordered suites; Architecture supplies rule-test evidence, not
  a substitute for any coverage input. Skipped required verification fails the gate.
- Additional instrumented suites may contribute only if declared and verified in the same
  manifest. Keep the E1.1 browser, layout-direction, and SQL Server restart results as separate
  required behavioral evidence. Do not turn those results into coverage hits or add Component
  and E2E to the normal CI test sequence.

## Matching points

Native JSON groups `module.dll` → document → type → full method signature → `Lines` and
`Branches`. Use the verified module build, canonical repository-relative document, full type
and method identity, and source line for a line key. Use all native `Line`, `Offset`,
`EndOffset`, `Path`, and `Ordinal` coordinates for a branch outcome in that method. Normalize
path strings for identity only; use native paths for filesystem operations. Match against the
inventory and retain the line and branch point sets separately.

A matching point is covered when any compatible suite reports `Hits > 0`. Do not add branch
counts, average percentages, infer a hit from adjacent statements, or merge conflicting
inventories. Reject duplicate JSON keys or collisions after normalization; duplicate attachment
copies may be deduplicated only when their bytes match.

## Approved exception records

Require a stable exception ID, scoped assembly, repository-relative source path and fingerprint,
exact member, and a line, native branch outcome, or exact member point set selector. Each record
includes the Principle IV category, rationale, evidence, and attributable review approval and
approval date. Record the approved scope with the source change so subsequent reviews can verify
it. A member exception must resolve to the reviewed point set; it is not a file pattern.

Admit only generated code with no project-authored behavior, demonstrably unreachable outcomes,
or inert placeholders explicitly outside the approved release scope and not relied on by supported
paths. Do not approve the migration tree or private EF constructors by category alone. A line
exception does not suppress branches implicitly. Reject unreviewed, stale, overlapping, unknown,
or ambiguous exceptions; re-review entries after code or scope changes. Validate approval records
without presenting machine validation as an approval decision.

## Result and exit status

Emit a scoped result with the manifest identity, contributing suites, failures or missing
inputs, and integer hit/total counts for raw and adjusted lines and branches **per layer**. List
uncovered points and each applied exception. Compute adjusted counts by removing exactly the
approved points from the raw sets, not by rounding displayed percentages. An empty or
unexplained denominator does not pass.

Exit successfully only when the evidence is valid and all three layers reach exactly 100%
adjusted line **and** branch coverage, with all required tests and NetArchTest rules passing.
An incomplete or invalid evidence set or an uncovered eligible point blocks publish and leaves
T023 open. Reaching the coverage percentage alone does not waive separate feature checks.

Verification-tool tests must cover a split hit across suites, two branches on the same line,
duplicate attachments, changed DLL/PDB or profile, missing points or modules, invalid reports,
stale or unapproved exceptions, and a genuinely uncovered reachable outcome that blocks release.
