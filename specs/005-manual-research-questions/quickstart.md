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

## 3. Verify degraded cases and presentation

Use the [existing Playwright E2E project](../../tests/Certus.E2ETests/Certus.E2ETests.csproj) with an isolated loopback Dashboard host for controlled response delays and failures. Use test doubles rather than interrupting a shared database. Once the planned feature fixtures and cases exist, run:

```powershell
dotnet test tests/Certus.E2ETests/ --filter "FullyQualifiedName~ManualResearchQuestion"
```

Confirm the feature cases were discovered and executed. A run with no matching cases, an unavailable browser, or a failed test-host setup does not establish acceptance. These isolated tests do not replace the SQL Server process restart in step 2.

- **AC-003 — failed save and retry**: Enter the sample from step 2 and inject a save failure before commit. Check that the error is distinct from success, nothing is written, and the raw draft text stays in the open form. Remove the fault and verify no retry starts on its own. Then explicitly submit the retained draft and verify exactly one record is saved with the same text.
- **AC-005 — initial list load**: Hold the initial list request pending while opening the page. Enter and edit a draft; confirm **Save** is disabled with a visible loading explanation and no submission can start. Complete the initial list request successfully in one run and report a list error in another. In both cases the draft is unchanged, normal manual saving becomes available, and there is no queued or automatic save. Confirm an explicit submission can proceed after each outcome when storage is otherwise available.
- **AC-009 — load failures**: Reuse the repository failure checks from step 1 and verify that failed list or detail loads show errors, not empty or missing results. A committed save followed by a failed list refresh still gets a save confirmation and a separate list error; this is not a failed-save retry case.
- **AC-004 — no providers**: Repeat all four manual actions with the normal unavailable-agent fallback and with a configured recording test adapter that fails if invoked. In both runs observe each applicable server-side provider boundary, not just the recording adapter or browser request log. Require zero invocation attempts and no question text forwarded. Do not start assisted refinement, configure real credentials, or connect to a real provider. Block unrelated external browser assets during the offline check.
- **AC-007–AC-009 — detail response order**: Hold a detail response pending while selecting a different known or missing reference. Arrange the earlier response to complete last. Only the active reference's result or error may be shown, with no overlapping operations against the same scoped context.
- **Release 1 direction readiness**: Render the direct pages under both LTR and RTL. Confirm the form, navigation, loading and error feedback, and multiline English/Persian detail remain usable without changing stored questions. This is not a test of translation completeness.

## 4. Run the required pre-merge checks

Before any production fix, record the [Test Mapping](../README.md#how-specs-map-to-tests), get the relevant tests approved, and verify that the targeted acceptance regression fails for the expected reason. Keep specification review separate from the results of running these tests. Reconcile the existing bUnit dependency in a separate change as documented in the [plan](./plan.md#constitution-check).

After any test-first correction, run the full suite in CI order. Use the repository's [coverage settings](../../coverage.runsettings) to verify the required 100% Domain, Application, and Infrastructure coverage separately from the focused run.

```powershell
dotnet test tests/Certus.Domain.Tests/
dotnet test tests/Certus.Application.Tests/
dotnet test tests/Certus.Infrastructure.Tests/
dotnet test tests/Certus.IntegrationTests/
dotnet test tests/Certus.ArchitectureTests/
```

Record the AC results and any skipped check. Mark a requirement verified only when its supporting automated or manual evidence passes; do not infer provider independence or real process-restart durability from green SQLite tests alone.
