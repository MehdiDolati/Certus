# Research: Manual Research Questions

**Feature**: [E1.1 — Direct research-question entry](./spec.md) | **Date**: 2026-12-08

## Historical design and acceptance baseline

These notes describe the pre-implementation design and test gaps. Current implementation and
verification results are recorded in [quickstart.md](./quickstart.md).

### Reuse the existing Research question path

- **Decision**: Keep the [002 workflow](../002-research-question/spec.md), Research aggregate and repository, `IResearchQuestionService`, `CertusDbContext`, and the current SQL Server migration. Keep the existing Dashboard routes.
- **Rationale**: The [aggregate](../../src/Certus.Domain/Research/Aggregates/ResearchQuestion.cs) assigns the identity and UTC creation time and preserves valid text untouched. The [service](../../src/Certus.Application/Research/ResearchQuestionService.cs) awaits save before returning a record. The [repository](../../src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs) queries by exact ID, orders the list newest first, and performs no-tracking reads. The existing [create/list page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor) and [detail page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor) expose that behavior without a second store.
- **Alternatives considered**: New CRUD routes, a second repository or aggregate, and a new migration. None would fill a demonstrated need in the direct path.

### Prove provider independence without using a live provider

- **Decision**: Exercise the manual path with no provider configured, then with a configured test adapter that records invocations and fails if called. Observe every applicable server-side provider boundary in both runs; require zero attempts to invoke a provider or forward question text. Use isolated host and provider settings, not shared credentials or services.
- **Rationale**: The manual service only depends on the repository, and [Infrastructure DI](../../src/Certus.Infrastructure/DependencyInjection.cs) registers it separately from the assisted workflow and unavailable-agent fallback. The detail page's optional E1.3 navigation is a different user action. The existing [integration test factory](../../tests/Certus.IntegrationTests/CustomWebApplicationFactory.cs) substitutes a working fake agent, so its passing tests do not prove an outage or a zero-call guarantee at the Dashboard boundary.
- **Alternatives considered**: A real provider outage is nondeterministic and not necessary. Static dependency inspection establishes the service boundary but does not replace a test of the complete manual path.

### Prove durability with a real restart

- **Decision**: Reuse SQLite fixtures for automated storage behavior and demonstrate restart durability against an isolated SQL Server database using the existing Dashboard startup migration.
- **Rationale**: [ResearchQuestionIntegrationTests](../../tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs) restart the in-process host while retaining the same open SQLite in-memory connection. That proves the second host uses saved rows, but not that a new Dashboard process can reopen those records from persistent SQL Server through its real routes.
- **Alternatives considered**: Recreating only a context, restarting only a test host, or merely refreshing the browser are each useful checks but do not prove the requested process restart.

### Retain the Release 1 presentation baseline

- **Decision**: Verify the manual flow with English/Persian question text in both LTR and RTL presentation. Keep direction out of the records. If the check fails, correct only E1.1 presentation that prevents using the workflow in both directions; do not add full translations or a global language switch in this slice.
- **Rationale**: The [Release 1 baseline](../../docs/product/release-1-scope.md#53-mandatory-from-the-beginning-localization-ready-architecture) requires direction-ready presentation. The question pages preserve whitespace in rendered text, but the current [app shell](../../src/Certus.Dashboard/Components/App.razor) defaults to English, the [layout](../../src/Certus.Dashboard/Components/Layout/MainLayout.razor) uses a physical-side border, and the save indicator uses direction-specific spacing. Unicode round-trip tests alone do not establish a working RTL layout.
- **Alternatives considered**: Treating Persian text storage as an RTL test omits interaction and layout. Localizing the whole Dashboard or changing storage would exceed this slice.

### Keep drafts in the open form and make saving explicit

- **Decision**: Apply the [approved UX decisions](./spec.md#clarifications). On a failed save (AC-003), retain the exact draft in the open form for manual retry. While the initial list is pending (AC-005), keep the form editable, disable **Save**, and explain why. Remove the restriction on either list success or error. Never queue or automatically submit or retry a save.
- **Rationale**: The [create handler](../../src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor#L98-L129) clears the input only after persistence succeeds and leaves it intact on a save error. The [Save control](../../src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor#L30-L40) and handler only guard against a submission already in progress, not a pending initial list read. That is a source-level gap against the clarified rule; the browser behavior has not yet been tested. Preventing submission until the first read settles also keeps operations on the shared scoped context sequential.
- **Alternatives considered**: Clearing or persisting a failed draft is unnecessary. Hiding the form would block drafting; queuing a save or retrying automatically would take the decision to submit away from the researcher.

### Verify detail response ordering before deciding on a fix

- **Decision**: In an isolated test host, change detail references with the earlier lookup pending. Arrange the earlier response to finish last and verify that it cannot replace the active reference's result. Keep actual operations on the shared scoped context sequential.
- **Rationale**: The [detail page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor) clears prior state before awaiting a lookup but does not validate that the same route parameter is still active before displaying the result. This timing failure was not reproduced by the baseline run.
- **Alternatives considered**: A new DbContext lifetime or navigation redesign would be disproportionate. Make no change if a controlled regression does not reproduce the issue; otherwise fix the responsible UI boundary.

### Testing tooling drift

- **Decision**: Treat the current Component run as diagnostic. Use the existing integration project and an isolated browser in the [existing Playwright E2E project](../../tests/Certus.E2ETests/Certus.E2ETests.csproj) for new verification. The repository-level constitution gate is blocked until the Component dependency and fixtures comply with the current pin.
- **Rationale**: The [Component project](../../tests/Certus.ComponentTests/Certus.ComponentTests.csproj#L11) references bUnit 2.15.2. The [constitution](../../.specify/memory/constitution.md#architecture-constraints) requires 1.35.x with MudBlazor 7. A green run on the newer version is not an exception to that rule.
- **Alternatives considered**: A downgrade without verifying existing fixtures, a silent amendment, or more coverage that relies on bUnit 2.x would all be unjustified in this slice.

## Acceptance evidence and remaining work

The ordinary save/list/retrieve/view path is the baseline. The earlier passing tests do not prove the clarified UI behavior or the outstanding runtime checks.

| Scenario | Existing evidence | Remaining verification |
|---|---|---|
| AC-001 — exact save | [Domain tests](../../tests/Certus.Domain.Tests/Research/ResearchQuestionTests.cs) cover text, identity, and UTC creation. [Repository tests](../../tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs) round-trip whitespace, line breaks, and Persian text. The [fresh-scope integration test](../../tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs) also asserts reloaded UTC kind. | Reuse the UTC test. Verify that the interactive save confirms success and the full detail text equals the exact submitted field value. |
| AC-002 — blank input | Domain tests cover null/empty/whitespace; [service tests](../../tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs) verify whitespace reaches no add; the page validates before calling the service. | Reuse validation tests and verify no record is added in the manual run. |
| AC-003 — failed save and retry | Service and repository tests exercise persistence failure. The page displays an error and retains the input. | Inject a failed save before commit. Verify the exact draft remains, no success is shown, and no automatic retry occurs. Remove the fault and verify one new save on explicit retry. Keep failed save distinct from a committed save followed by a list-load error. |
| AC-004 — provider independence | Direct DI/service boundaries contain no provider dependency; an existing fake agent is not evidence that no provider is invoked. | Exercise all four actions with no provider and with a configured fail-if-called provider, observing every applicable server-side provider boundary. Assert zero invocation attempts and no outbound question content. |
| AC-005 — same-session list, duplicates, and initial load | The repository and integration fixtures prove separate IDs and newest-first ordering. The page refreshes after a save and displays entries linked by ID. No initial-load **Save** restriction is present in the current page. | Keep the duplicate and ordering check. Hold the initial list request pending and verify editability, disabled **Save**, and an explanation. Test success and failure separately; both must restore manual saving without a queued or automatic save. |
| AC-006 — empty list | The Dashboard has an explicit, successful empty state and entry form. | Start the manual run with an empty question collection. |
| AC-007 — restart and read-only detail | The in-process integration restart preserves the record; the detail page uses the exact reference and shows full text and creation date. | Stop and restart the Dashboard process with the same isolated SQL database; verify list navigation and the saved detail link, unchanged records, and verbatim readback. |
| AC-008 — unknown reference | The service returns `null` for a missing ID and the detail page clears prior state before looking up the route parameter. | Verify an unused well-formed reference in a nonempty store. Include a pending earlier lookup in the rapid-navigation check; no substitute or stale content. |
| AC-009 — failed list or detail load | Repository tests cover both failures; the Dashboard distinguishes failures from an empty list or missing detail. | Check failure after a known record was loaded, including when lookups complete out of order; do not display stale content as success or turn a failure into absence. |

## Planning baseline run

The earlier [quickstart diagnostic run](./quickstart.md#1-run-the-baseline) used cached dependencies (`--no-restore`): Domain 8, Application 7, Infrastructure 6, Integration 3, Architecture 10 (unfiltered), and Component 13. **47 passed, 0 failed, 0 skipped.** Component counts are diagnostic because of the version mismatch. No tests were rerun for this plan refresh. The earlier run did not execute a browser session, a SQL Server restart, the provider-sentinel scenarios or controlled timing cases, or measure full coverage.

Both UX clarifications are resolved and their regressions passed. The original bUnit mismatch was
resolved by [PR #71](https://github.com/MehdiDolati/Certus/pull/71); the preceding notes describe the
pre-repair planning baseline. The [quickstart](./quickstart.md) records implementation and restart
results. T023 is the only open task.

## T023 coverage research — Constitution v2.0.0

### Collect coverage points from one verified Release build

- **Decision**: Use the existing Coverlet VSTest collector (`coverlet.collector` 6.0.4) with a
  separate full-scope profile emitting native JSON and Cobertura. Build once in Release and run
  the contributing suites without rebuilding. Retain one primary `coverage.json` per suite and
  tie it to the test result, source snapshot, instrumentation profile, and production DLL/PDB
  fingerprints. Only the three production assemblies are measured for this gate.
- **Rationale**: Current Release copies of the production binaries and symbols match across the
  contributing test projects. Native JSON retains documents, types, methods, line hits, and
  branch `Line`, `Offset`, `EndOffset`, `Path`, `Ordinal`, and `Hits`. Cobertura summaries do not
  establish which individual branch outcomes two suites share. TRX may contain a second copy of
  the collector attachment; it is not another measurement.
- **Alternatives considered**: Averaging suite percentages, adding covered-branch counts, or
  combining older runs can each create a false pass. Keep the earlier Cobertura figures as
  historical measurements rather than translating them into scoped coverage.

### Establish an independent inventory and combine compatible hits

- **Decision**: Produce a full same-build zero-hit inventory using Coverlet's pinned preparation
  and reporting engine on disposable copies, independent of the suite reports. Validate the
  adapter in the tooling task and audit scoped assemblies against their matching PE/PDB metadata
  for omissions. Merge matching hits by point, using separate line and native branch identities;
  a point is covered if any compatible suite hits it. Missing required inputs, missing modules,
  different builds, or incomplete inventories block the gate.
- **Rationale**: The gate covers all reachable, supported behavior in those production layers,
  not just E1.1 or a single suite. An inventory assembled only from the submitted reports cannot
  detect points omitted by every suite. Same-build integration tests can supply hits for EF
  materialization, such as the fresh-scope Research read. A browser or SQL Server process check
  is behavioral evidence, not a coverage hit without compatible instrumentation.
- **Alternatives considered**: Coverlet `MergeWith` combines hits but does not establish
  provenance or a complete denominator. Treating a missing module or functional pass as full
  coverage also hides gaps. If the pinned inventory adapter or instrumentation audit cannot
  account for scoped points, do not proceed with a percentage-based approximation.

### Apply only reviewed, exact exceptions after collection

- **Decision**: Collect raw points first. Apply only specific, version-controlled exceptions with
  evidence and reviewer approval in the adjusted report. The new ledger starts empty. Do not
  inherit the migration-tree filter in [coverage.runsettings](../../coverage.runsettings). Assess
  only exact points meeting Principle IV after raw collection and review.
- **Rationale**: Raw and adjusted numbers must be independently reproducible. The existing
  migration tree includes [authored SQL backfill](../../src/Certus.Infrastructure/Migrations/20260720120659_AddEANamesAndFixBackfill.cs),
  so the tree is not wholly generated. Reachable error paths and EF materializers still need test
  evidence. A candidate description, previous filter, or implicit collector omission is not approval.
- **Alternatives considered**: Broad file filters, percentage waivers, and exempting a whole member
  for one unreachable branch would hide supported behavior.

### Preserve existing tests and enforce the new gate before publish

- **Decision**: Plan a small .NET 10 verifier in `tools/Certus.CoverageVerifier/` and a thin
  PowerShell collection runner in `tools/coverage/`. Maintain Domain → Application → Infrastructure
  → Integration → Architecture order, all NetArchTest rules, and separate E1.1 feature, RTL/LTR,
  and SQL Server restart checks. Align repository guidance and existing CI verification before
  publish. The [proposed contract](./contracts/scoped-coverage.md) defines the inputs and result.
- **Rationale**: .NET supplies strict JSON parsing and PE/PDB metadata readers; PowerShell can
  invoke the existing test projects and capture their artifacts. [The current workflow](../../.github/workflows/build.yml)
  runs the five test suites but does not enforce a coverage gate. A scoped verifier must add
  enforcement, not replace any behavioral check.
- **Alternatives considered**: An external merge package adds a dependency without establishing
  the required provenance. Moving browser and Docker-dependent checks into the normal CI sequence
  would change unrelated gates. Keep those checks separate and require them for feature acceptance.

No policy clarification is outstanding. Implementing and proving the verifier, reviewing
candidate exceptions, and obtaining new passing evidence remain work; none is approved by this plan.
