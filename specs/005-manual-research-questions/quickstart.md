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

- **AC-003 and AC-009**: Reuse the isolated repository failure checks from step 1 and verify Dashboard error states in an isolated test host. A failed save is not confirmed, and a failed list or detail load is not displayed as absence. A committed save followed by a failed list refresh still gets a save confirmation and a separate list error. Use test doubles; do not interrupt a shared database. The existing Component suite is diagnostic only until the bUnit version mismatch in the [plan](./plan.md#constitution-check) is resolved.
- **AC-004**: Step 2 exercises the unconfigured condition. Repeat all four manual actions with the normal unavailable-agent fallback and with a configured recording test adapter that would fail on invocation. Verify both flows succeed, the adapter receives zero calls, and no question text is forwarded. Do not select the assisted-refinement action or connect to a real provider. Use server-side counters rather than browser request logs alone. In a clean offline run, block unrelated external assets such as the current app shell's font stylesheet and verify that the manual workflow is still usable. The provider-sentinel check is planned coverage, not part of the baseline suite.
- **AC-005, AC-007–AC-009 timing checks**: In an isolated test host, hold a list response pending while attempting to save, then hold a detail response pending while switching to a different known or missing reference. Complete the first detail request last. Require no overlapping operations on a shared context and render only the active reference's result or error. These are targeted checks, not already reproduced failures.
- **Release 1 direction readiness**: Render the direct pages under both LTR and RTL direction using an isolated browser session. Confirm the form, navigation, pending and error feedback, and multiline English/Persian detail remain usable. Confirm direction does not change the question records. This is not a test of translation completeness.

## 4. Run the required pre-merge checks

Reconcile the existing bUnit dependency with the constitution before declaring the repository compliant. After any test-first correction, run the full suite in CI order. Use the repository's [coverage settings](../../coverage.runsettings) to check the required Domain, Application, and Infrastructure coverage separately from the focused run.

```powershell
dotnet test tests/Certus.Domain.Tests/
dotnet test tests/Certus.Application.Tests/
dotnet test tests/Certus.Infrastructure.Tests/
dotnet test tests/Certus.IntegrationTests/
dotnet test tests/Certus.ArchitectureTests/
```

Record the AC results and any skipped check. Mark a requirement verified only when its supporting automated or manual evidence passes; in particular, the no-provider and SQL Server restart checks must not be inferred from green SQLite tests alone.
