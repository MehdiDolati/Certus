# Research: Manual Research Questions

**Feature**: [E1.1 — Direct research-question entry](./spec.md) | **Date**: 2026-12-08

## Decisions

### Reuse the existing Research question path

- **Decision**: Keep the [002 workflow](../002-research-question/spec.md), Research aggregate and repository, `IResearchQuestionService`, `CertusDbContext`, and the current SQL Server migration. Keep the existing Dashboard routes.
- **Rationale**: The [aggregate](../../src/Certus.Domain/Research/Aggregates/ResearchQuestion.cs) assigns the identity and UTC creation time and preserves valid text untouched. The [service](../../src/Certus.Application/Research/ResearchQuestionService.cs) awaits save before returning a record. The [repository](../../src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs) queries by exact ID, orders the list newest first, and performs no-tracking reads. The existing [create/list page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor) and [detail page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor) expose that behavior without a second store.
- **Alternatives considered**: New CRUD routes, a second repository or aggregate, and a new migration. None would fill a demonstrated need in the direct path.

### Prove provider independence without using a live provider

- **Decision**: Exercise the manual path with no provider configured, then with a configured test adapter which records invocations and fails if called. Require zero invocations and no forwarding of the question text. Use isolated host and provider settings, not shared credentials or services.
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

### Verify the two UI timing edges before deciding on a fix

- **Decision**: Use a controlled delay to test submission during the initial list query, and to test two rapid detail navigations whose reads finish in reverse order. Require no concurrent use of a scoped context and no result that belongs to the old reference on the new route.
- **Rationale**: The [create/list page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor) awaits create and refresh in sequence, but the save control is gated by submission state, not the pending initial read. The [detail page](../../src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor) clears prior state before awaiting a lookup but does not validate that the same route parameter is still active before displaying the result. These are plausible races, not failures reproduced by the baseline run.
- **Alternatives considered**: A new DbContext lifetime or navigation redesign would be disproportionate. Make no change if existing host behavior prevents the overlap; otherwise enforce sequencing or stale-result protection at the responsible UI boundary.

### Testing tooling drift

- **Decision**: Treat the current Component run as diagnostic. Use the existing integration project and an isolated browser for new verification. The repository-level constitution gate is blocked until the Component dependency and fixtures comply with the current pin.
- **Rationale**: The [Component project](../../tests/Certus.ComponentTests/Certus.ComponentTests.csproj#L11) references bUnit 2.15.2. The [constitution](../../.specify/memory/constitution.md#architecture-constraints) requires 1.35.x with MudBlazor 7. A green run on the newer version is not an exception to that rule.
- **Alternatives considered**: A downgrade without verifying existing fixtures, a silent amendment, or more coverage that relies on bUnit 2.x would all be unjustified in this slice.

## Acceptance evidence and remaining work

The static review found no confirmed mismatch in the ordinary save/list/retrieve/view path. The table distinguishes passing evidence from scenarios that still need a runtime check.

| Scenario | Existing evidence | Remaining verification |
|---|---|---|
| AC-001 — exact save | [Domain tests](../../tests/Certus.Domain.Tests/Research/ResearchQuestionTests.cs) cover text, identity, and UTC creation. [Repository tests](../../tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs) round-trip whitespace, line breaks, and Persian text. The [fresh-scope integration test](../../tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs) also asserts reloaded UTC kind. | Reuse the UTC test. Verify that the interactive save confirms success and the full detail text equals the exact submitted field value. |
| AC-002 — blank input | Domain tests cover null/empty/whitespace; [service tests](../../tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs) verify whitespace reaches no add; the page validates before calling the service. | Reuse validation tests and verify no record is added in the manual run. |
| AC-003 — failed save | Service and repository tests exercise persistence failure. The page displays a save error instead of a positive confirmation and retains the input. | Reuse failure checks. Keep failed save distinct from a committed save followed by a list-load error. |
| AC-004 — provider independence | Direct DI/service boundaries contain no provider dependency; the existing integration fixture substitutes an agent rather than proving either provider condition at the UI boundary. | Exercise all four actions with no provider and with a configured fail-if-called provider. Assert zero invocations and no outbound question content. |
| AC-005 — same-session list and duplicate text | The repository and integration fixtures prove separate IDs and newest-first ordering. The page refreshes after a save and displays entries keyed and linked by ID. Reads do not write. | Confirm the sequence against the real Dashboard and reproduce the save-during-initial-list-load timing edge with a controlled delay. |
| AC-006 — empty list | The Dashboard has an explicit, successful empty state and entry form. | Start the manual run with an empty question collection. |
| AC-007 — restart and read-only detail | The in-process integration restart preserves the record; the detail page uses the exact reference and shows full text and creation date. | Stop and restart the Dashboard process with the same isolated SQL database; verify list navigation and the saved detail link, unchanged records, and verbatim readback. |
| AC-008 — unknown reference | The service returns `null` for a missing ID and the detail page clears prior state before looking up the route parameter. | Verify an unused well-formed reference in a nonempty store. Include a pending earlier lookup in the rapid-navigation check; no substitute or stale content. |
| AC-009 — failed list or detail load | Repository tests cover both failures; the Dashboard distinguishes failures from an empty list or missing detail. | Check failure after a known record was loaded, including when lookups complete out of order; do not display stale content as success or turn a failure into absence. |

## Planning baseline run

The [quickstart's local diagnostic run](./quickstart.md#1-run-the-baseline) used cached dependencies (`--no-restore`): Domain 8, Application 7, Infrastructure 6, Integration 3, Architecture 10 (unfiltered), and Component 13. **47 passed, 0 failed, 0 skipped.** Component counts are diagnostic because of the version mismatch. This run did not execute a browser session, a SQL Server restart, the provider-sentinel scenarios or controlled timing cases, or measure full coverage.

No technical clarification is outstanding. The remaining items are acceptance evidence or conditional, test-first corrections within the existing design. The separate Component dependency gate remains blocked.
