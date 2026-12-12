# Quickstart: Verify Manual Research Questions

[Specification](./spec.md) · [Dashboard contract](./contracts/dashboard-research-questions.md) · [Data model](./data-model.md)

## Prerequisites

- A .NET SDK that supports `net10.0` and the .NET 10 runtime. Run commands from the repository root.
- An isolated local SQL Server database for the Dashboard restart check. Set `ConnectionStrings__DefaultConnection` for the terminal that runs the Dashboard. The existing startup path applies the Research migration; see the [002 migration smoke check](../002-research-question/quickstart.md#migration-smoke-check). Do not point the test run at a shared or production database.
- No AI or external provider account is needed. Use only local test configuration and synthetic question text.

## 1. Run the baseline

Run in this order. The first four commands select the existing Research Question fixtures, Architecture runs unfiltered, and the optional Component suite comes last. Add `--no-restore` if assets are already available.

```powershell
dotnet test tests/Certus.Domain.Tests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.Application.Tests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.Infrastructure.Tests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.IntegrationTests/ --filter "FullyQualifiedName~ResearchQuestion"
dotnet test tests/Certus.ArchitectureTests/
dotnet test tests/Certus.ComponentTests/ --filter "FullyQualifiedName~ResearchQuestion"
```

Expected: the tests pass. Reuse their checks for validation, stored data, ordering, and failure states. The SQLite restart fixture uses an open in-memory connection; it is not the process-restart check below.

**T001 Release baseline**: `dotnet restore Certus.slnx` and `dotnet build Certus.slnx --configuration Release --no-restore` succeeded (29 warnings, 0 errors). The focused suites passed in order: Domain 8, Application 7, Infrastructure 6, Integration 3, Architecture 10 (unfiltered), and Component 13 with the repaired bUnit pin. **47 passed, 0 failed, 0 skipped.** This is baseline evidence, not a browser, provider-independence, SQL Server restart, or full-coverage result.

## 2. Exercise the Dashboard with no providers configured

With only the required local application and storage settings available, start the Dashboard using the loopback development profile:

```powershell
dotnet run --project src/Certus.Dashboard/ --launch-profile http
```

1. Open [Research Questions](http://localhost:5046/research/questions) against a database with no question records. Confirm the page explains how to start (AC-006).
2. Submit an empty value, then a value consisting of spaces. Confirm validation feedback and that no list entry is created (AC-002).
3. Save the sample below with two spaces before the first character and two after the last. Confirm the save, then open the entry. Verify that the detail displays its creation date and compare the submitted field value with the detail's raw text, not a whitespace-normalized comparison (AC-001). Reuse the integration test for the reloaded UTC timestamp.

   ```text
   Does a range break predict higher volatility?
   آیا تغییر دامنه نوسان بیشتر را پیش‌بینی می‌کند؟
   ```

4. Save the same text again after the first record is visible. Without restarting, confirm both entries appear, newer first, and each opens a distinct detail link (AC-005). Save both URLs for the next step.
5. Stop the Dashboard process with Ctrl+C. Restart it with the same command and database, without reseeding or resetting them. Verify both records are still in the list, and open each saved detail URL directly as well as from the list. Verify the full text and same creation date; compare the records before and after readback to confirm no writes (AC-007).
6. Open a well-formed question reference that does not exist while the known records are still present. Verify not found and no other question in its place (AC-008).

**Verified SQL Server restart (T017)**: [SqlServerResearchQuestionRestartTests.cs](../../tests/Certus.E2ETests/Research/SqlServerResearchQuestionRestartTests.cs) ran the published Release Dashboard against a disposable local SQL Server 2022 container. After the real process restart (PID 25060 → 28564), both equal-text records opened from their saved-list links and by their original URLs with exact wording and timestamps. The database rows matched before restart, after restart, and after readback. The opt-in test passed: 1 executed, 0 failed, 0 skipped.

To repeat this check, use a local Docker daemon with the SQL Server image already cached; the test uses loopback and owns the database and both Dashboard processes. Set the browser channel only if using a supported installed browser.

```powershell
$published = Join-Path $PWD "TestResults/e11-restart-$([Guid]::NewGuid().ToString('N'))"
dotnet publish src/Certus.Dashboard/Certus.Dashboard.csproj --configuration Release --output $published
$env:CERTUS_E11_PUBLISHED_DASHBOARD = $published
$env:CERTUS_E2E_BROWSER_CHANNEL = 'msedge'
dotnet test tests/Certus.E2ETests/Certus.E2ETests.csproj --configuration Release --filter "FullyQualifiedName~SqlServerResearchQuestionRestartTests"
```

A skipped restart test does not count as AC-007 evidence.

## 3. Verify degraded cases and presentation

Use the [existing Playwright E2E project](../../tests/Certus.E2ETests/Certus.E2ETests.csproj) with an isolated loopback Dashboard host for controlled response delays and failures. Use test doubles rather than interrupting a shared database. Once the planned feature fixtures and cases exist, run:

```powershell
dotnet test tests/Certus.E2ETests/ --filter "FullyQualifiedName~ManualResearchQuestion"
```

Confirm the feature cases were discovered and executed. A run with no matching cases, an unavailable browser, or a failed test-host setup does not establish acceptance. These isolated tests do not replace the SQL Server process restart in step 2.

When the bundled browser cannot be installed, the fixture accepts an installed Playwright channel through `CERTUS_E2E_BROWSER_CHANNEL` (for example `msedge`). It still fails if the browser cannot start.

**Pre-change browser run**: the installed Edge channel executed all 15 feature cases: 10 passed, 5 failed, none skipped. The failures reproduced exactly three issues: explicit retry after an intercepted EF pre-commit failure wrote two rows (AC-003); **Save** remained enabled during both held initial-list outcomes (AC-005); a late detail success replaced the active result and a late error displaced it (AC-007–AC-009). The provider cases passed in both modes. These were regression results for review, not acceptance sign-off.

**Post-change browser run**: the same Edge channel executed **17 cases: 17 passed, 0 failed, 0 skipped**, including all five regressions, both provider modes, and the left-to-right/right-to-left checks. The approved fixes discard failed pending inserts before explicit retry, prevent submission while the initial list is loading, and preserve the active detail when an earlier response completes. Tests confirmed preserved English/Persian text in both directions; no separate presentation fix was needed.

- **AC-003 — failed save and retry**: Enter the sample from step 2 and inject a save failure before commit. Check that the error is distinct from success, nothing is written, and the raw draft text stays in the open form. Remove the fault and verify no retry starts on its own. Then explicitly submit the retained draft and verify exactly one record is saved with the same text.
- **AC-005 — initial list load**: Hold the initial list request pending while opening the page. Enter and edit a draft; confirm **Save** is disabled with a visible loading explanation and no submission can start. Complete the initial list request successfully in one run and report a list error in another. In both cases the draft is unchanged, normal manual saving becomes available, and there is no queued or automatic save. Confirm an explicit submission can proceed after each outcome when storage is otherwise available.
- **AC-009 — load failures**: Reuse the repository failure checks from step 1 and verify that failed list or detail loads show errors, not empty or missing results. A committed save followed by a failed list refresh still gets a save confirmation and a separate list error; this is not a failed-save retry case.
- **AC-004 — no providers**: Repeat all four manual actions with the normal unavailable-agent fallback and with a configured recording test adapter that fails if invoked. In both runs observe each applicable server-side provider boundary, not just the recording adapter or browser request log. Require zero invocation attempts and no question text forwarded. Do not start assisted refinement, configure real credentials, or connect to a real provider. Block unrelated external browser assets during the offline check.
- **AC-007–AC-009 — detail response order**: Hold a detail response pending while selecting a different known or missing reference. Arrange the earlier response to complete last. Only the active reference's result or error may be shown, with no overlapping operations against the same scoped context.
- **Release 1 direction readiness**: Render the direct pages under both LTR and RTL. Confirm the form, navigation, loading and error feedback, and multiline English/Persian detail remain usable without changing stored questions. This is not a test of translation completeness.

## 4. Run the required pre-merge checks

Before any production fix, record the [Test Mapping](../README.md#how-specs-map-to-tests), get the relevant tests approved, and verify that the targeted acceptance regression fails for the expected reason. Keep specification review separate from the results of running these tests. The separately verified bUnit repair is recorded in the [plan](./plan.md#constitution-check).

### Scoped coverage workflow (planned)

The commands below apply once T025's production inventory audit passes and the T027 runner is
verified. The scoped profile, empty exception ledger, and verifier exist, but the gate is not
active. See the [scoped coverage contract](./contracts/scoped-coverage.md) for its inputs.

**T023 test-first evidence**: The reviewer approved the written verifier and inventory fixtures.
Against a no-op baseline, 35 assertions failed as expected and the independent native collector
smoke test passed (36 executed, 0 skipped). This is not a passing verifier or a coverage result.

**T025–T026 verification (2026-12-09)**: All 36 approved fixture cases passed in Release with no
skips, including exact native probe parity and rejection of missing authored probes. The full
solution restored and built with .NET SDK 10.0.404 (29 warnings, 0 errors).

**Production inventory blocked**: The verifier's `inventory` command exited `2` on that Release
build. It rejected all three production modules and emitted no verified inventory. The audit
confirmed that [the `BacktestCompleted` initializers](../../src/Certus.Domain/Strategy/Events/BacktestCompleted.cs#L8-L9)
have visible PDB points in the parameterless constructor at `IL_0000` and `IL_000b`, but no native
line probes for that member. Coverlet 6.0.4 [skips compiler-generated constructors](https://github.com/coverlet-coverage/coverlet/blob/v6.0.4/src/coverlet.core/Instrumentation/Instrumenter.cs#L507-L514),
including this constructor with project-authored logic. All six original DLL/PDB hashes were
unchanged. The audit diagnostics are not coverage misses or exception candidates. T025 remains
open, the ledger stays empty, and the runner and CI gate have not been enabled.

1. From the repository root, restore and build the solution **once**. Capture the Release
   DLL/PDB identities and production source snapshot before running tests. Do not change the
   measured source or rebuild between contributing suites.

   ```powershell
   dotnet restore Certus.slnx
   dotnet build Certus.slnx --configuration Release --no-restore
   $run = Join-Path $PWD "TestResults/coverage-gate/$([Guid]::NewGuid().ToString('N'))"
   & ./tools/coverage/Invoke-ScopedCoverage.ps1 -ResultsDirectory $run
   ```

2. The runner preserves Domain → Application → Infrastructure → Integration → Architecture
   order. Domain through Integration contribute primary `coverage.json` reports using
   `coverage/scoped.runsettings`, `--configuration Release --no-build --no-restore`, and distinct
   suite result directories. Architecture must pass all NetArchTest rules. Verify the required
   suites ran without failures or skipped required checks. For required disposable SQL initializer
   verification, set `CERTUS_TEST_SQL_INITIALIZER=1` with the cached local SQL Server image; a
   skipped initializer run is not evidence for that path.
3. Inspect raw missed points against the full same-build inventory. Test reachable paths in
   the appropriate suite, including EF materialization via integration. Review each candidate
   against Principle IV and apply only exact, approved `coverage/scoped-exceptions.json` entries.
   The initial ledger is empty. Do not enable the old migration-tree filter or other blanket
   exclusions to make the numbers pass.
4. Record raw and adjusted line and branch counts for each of the three production layers,
   the build identity, and applied exceptions. Missing artifacts, unexplained inventory gaps,
   or any uncovered eligible point block the gate. Preserve the separate focused browser,
   direction-readiness, and SQL Server restart checks in steps 2 and 3. They do not add coverage
   without compatible instrumentation. Rerun required behavioral evidence if affected production
   inputs changed or the earlier result is not applicable. T031 stays unchecked until all
   requirements pass under v2.0.0.

### Historical per-suite evidence (not scoped verification)

The following results were collected with the old profile and are preserved for comparison.
They do not supply point-level inputs or exception approval for v2.0.0.

**Follow-up CI-order run**: Domain 842, Application 284, Infrastructure 181, Integration 34, and Architecture 10 passed: **1,351 passed, 0 failed, 0 skipped**. All 17 focused feature browser cases and the separate SQL Server restart test also passed. Coverage was collected for each required layer with unchanged `coverage.runsettings`:

| Layer | Line before → after | Branch before → after |
|---|---:|---:|
| Domain | 94.04% → 98.04% | 95.63% → 96.97% |
| Application | 99.66% → 99.66% | 89.37% → 97.56% |
| Infrastructure | 83.71% → 88.26% | 80.38% → 84.80% |

T017 is verified. T023 remains open because the required 100% coverage gate was not met. No coverage exclusions or production changes were made in the follow-up.

**Initializer coverage follow-up**: Domain 844, Application 286, Infrastructure 192, Integration 34, and Architecture 10 passed in order: **1,366 passed, 0 failed, 0 skipped**. All 17 focused feature browser cases passed again. The verified SQL Server restart uses the unchanged production code from T017.

`CERTUS_TEST_SQL_INITIALIZER=1` enabled the [disposable SQL Server initializer test](../../tests/Certus.Infrastructure.Tests/Persistence/DatabaseInitializerTests.cs). It passed fresh creation, migration replay with an existing question, and legacy initialization with both absent and empty migration history. All four [configuration precedence cases](../../tests/Certus.Infrastructure.Tests/Persistence/DesignTimeDbContextFactoryTests.cs) passed without opening a database connection. Enable the opt-in only with a local Docker daemon and the SQL Server image already cached; a skipped test does not verify initialization.

| Layer | Line | Branch |
|---|---:|---:|
| Domain | 98.04% | 97.65% |
| Application | 99.66% | 98.08% |
| Infrastructure | 92.66% | 90.00% |

The figures come from the three primary Cobertura attachments printed by the old collector;
the extra TRX attachment copy is not a separate run. These historical percentages do not
verify the scoped gate. T023 remains open pending the new verifier, reviewed exceptions, and
passing same-build evidence.
