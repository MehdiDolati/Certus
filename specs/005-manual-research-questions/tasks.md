---
description: "Verification and implementation tasks for Manual Research Questions"
---

# Tasks: Manual Research Questions

**Input**: Design documents from `specs/005-manual-research-questions/`

**Prerequisites**: [Plan](./plan.md), [specification and clarifications](./spec.md), [research](./research.md), [data model](./data-model.md), [Dashboard contract](./contracts/dashboard-research-questions.md), and [quickstart](./quickstart.md).

**Tests**: Reuse existing tests where they cover the acceptance criteria. Before changing production code, map the relevant tests to the spec, obtain approval, and demonstrate that the regression fails for the expected reason. If all relevant checks pass, leave the existing implementation in place.

**Organization**: Tasks are grouped by user story. E1.1 uses the existing `002` workflow; it adds no production schema, project, route, or provider integration. Drafts remain transient form state.

## Format: `[ID] [P?] [Story?] Description`

- **[P]**: Can run alongside the other identified tasks after their prerequisites, without shared-file conflicts.
- **[Story]**: US1, US2, or US3. Setup, foundational, and cross-cutting tasks are not story-labelled.

## Path Conventions

File paths in tasks are repository-root-relative. Files named as new test files are additions to the existing `Certus.E2ETests` project, not new projects or dependencies.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Reuse the existing .NET 10 solution and establish a baseline before changing anything.

- [X] T001 Restore and build `Certus.slnx` using the repository build commands. Run the focused baseline in `specs/005-manual-research-questions/quickstart.md` in CI order and record the result there. Treat any Component results as diagnostic while T002 is unresolved; do not count them as compliance evidence.

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Reconcile governance and reviewer gates, establish test traceability, and prepare the isolated fixture.

- [X] T002 [P] Verify that a separately reviewed change has restored the constitution-required bUnit 1.35.x pin in `tests/Certus.ComponentTests/Certus.ComponentTests.csproj` and that the compatible fixtures pass. Record the evidence and recheck the gate in `specs/005-manual-research-questions/plan.md`. Leave this task open until the fix is present on the branch; do not change the pin or constitution as part of E1.1.
- [X] T003 [P] Obtain reviewer sign-off on the already recorded CHK011 and CHK012 decisions in `specs/005-manual-research-questions/spec.md` and `specs/005-manual-research-questions/checklists/manual-workflow.md`. Have the reviewer reconcile the specification-only review in `specs/005-manual-research-questions/checklists/requirements.md` before invoking implementation. Do not require later runtime results to close this specification review; leave those checks pending in `specs/005-manual-research-questions/quickstart.md` until they run. Do not change reviewer markers without approval.
- [X] T004 After T003, create the initial Test Mapping table for AC-001 through AC-009 in `specs/005-manual-research-questions/spec.md` using the evidence in `specs/005-manual-research-questions/research.md`. Link existing test files and methods, distinguish planned cases and manual checks, and finalize the actual method links and test approval for each affected criterion before any production fix. T022 updates the table with final evidence; it is not the first mapping step.
- [X] T005 After T002–T004, create `tests/Certus.E2ETests/Research/ManualResearchQuestionBrowserFixture.cs` using the existing .NET 10 test-host and Playwright dependencies. Run the Dashboard on loopback under `Testing` with an isolated SQLite connection kept open for the test lifetime and `EnsureCreated`. Provide test-only save/list/detail failures and controlled response delays. In one mode leave providers unconfigured; in the other use a configured fail-if-called adapter. Observe attempted invocations and question content at each applicable server-side provider boundary in both modes. Use synthetic data and fail on setup errors; do not use bUnit, a live provider, or a shared database.

**Checkpoint**: The product decisions are recorded. The separate bUnit correction and reviewer sign-off are still prerequisites; complete them before guarded implementation. Start story work only once the foundation and isolated fixture are ready.

## Phase 3: User Story 1 - Save an Already Formulated Question (Priority: P1) MVP

**Goal**: Save valid researcher-supplied text without a provider, and preserve the exact draft for manual retry if the save fails.

**Independent Test**: In an empty isolated host, confirm one valid submission persists the exact text, stable reference, and UTC creation time. Blank input saves nothing. A pre-commit failure keeps the draft in the open form, makes no automatic retry, and saves exactly one record when the researcher explicitly retries after recovery. Use the existing read paths for provider verification.

### Tests for User Story 1

- [X] T006 [P] [US1] Run the existing exact-text, identity, UTC, invalid submission, and failed-save cases for AC-001 through AC-003 in `tests/Certus.Domain.Tests/Research/ResearchQuestionTests.cs`, `tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs`, `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs`, and `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs`. Reuse the fresh-scope UTC assertion and extend these fixtures only for missing approved coverage.
- [X] T007 [P] [US1] Cover AC-001 through AC-003 in `tests/Certus.E2ETests/Research/ManualResearchQuestionCreateTests.cs`. Verify exact save/readback and no record for blank input. Inject a pre-commit failure and assert no write or success confirmation and exact draft retention. Remove the fault, verify zero automatic retry attempts, then explicitly resubmit and assert exactly one record with the retained text.
- [X] T008 [P] [US1] Cover AC-004 in `tests/Certus.E2ETests/Research/ManualResearchQuestionProviderIndependenceTests.cs` using both modes from T005. Complete create, list, retrieve by reference, and view, and verify zero invocation attempts and no forwarded question text at every applicable server-side provider boundary. Do not rely on a single fake or browser request logs. Block unrelated external browser assets and do not select assisted refinement or contact a real provider.

### Implementation for User Story 1

- [X] T009 [US1] Verify and reuse the current save path in `src/Certus.Domain/Research/Aggregates/ResearchQuestion.cs`, `src/Certus.Application/Research/ResearchQuestionService.cs`, and `src/Certus.Infrastructure/Persistence/Configurations/ResearchQuestionConfiguration.cs`, using the canonical definitions of [`ResearchQuestion.Id`](./data-model.md#researchquestion), [`ResearchQuestion.QuestionText`](./data-model.md#researchquestion), and [`ResearchQuestion.CreatedAt`](./data-model.md#researchquestion). Apply the T004 mapping and test approval before correcting any reproduced T006 or T007 save-path regression; retain the existing mapping and migration if the tests pass.
- [X] T010 [US1] Retain the form in `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor` unless T007 demonstrates an approved create-form regression. If an approved T008 regression finds a provider call on any of the four actions, fix only the boundary responsible for it: that same create/list page, `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor`, `src/Certus.Application/Research/ResearchQuestionService.cs`, or the existing composition roots (`src/Certus.Dashboard/Program.cs`, `src/Certus.Infrastructure/DependencyInjection.cs`) if wiring caused it. Follow T004 and rerun T006–T008 after any fix. Do not introduce a production provider dependency.

**Checkpoint**: The direct save, failure, and explicit retry outcomes are independently verifiable, and the existing read flows remain available without providers.

## Phase 4: User Story 2 - Browse Saved Questions (Priority: P2)

**Goal**: Show same-session saves in order, keep duplicate wording separately addressable, and prevent saving without blocking drafting during the initial list load.

**Independent Test**: Use seeded data to verify newest-first entries with distinct references for identical text, and an empty store to verify guidance. While the first list request is held pending, verify editable text and an explained disabled **Save**. After list success and after a list error, verify manual saving returns without a queued or automatic save.

### Tests for User Story 2

- [X] T011 [P] [US2] Reuse the duplicate/order fixture in `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs` for AC-005. Confirm separate stable references using distinct creation times and compare records before and after the query without relying on tracked instances. Extend the existing test only if that evidence is missing.
- [X] T012 [P] [US2] Cover AC-005, AC-006, and the list branch of AC-009 in `tests/Certus.E2ETests/Research/ManualResearchQuestionListTests.cs`. Check same-session order, separate links, empty guidance, and independent post-commit list errors. Hold the initial list request pending and verify that the form is editable, **Save** is disabled with a visible explanation, and submission cannot start. Release the request successfully and with an error in separate cases. For both, verify unchanged draft text, no queued or automatic save, and one save only after explicit submission when storage is available. Assert no overlapping scoped context operations.

### Implementation for User Story 2

- [X] T013 [US2] Retain or, only on an approved failing T011 case, correct the read-only list query in `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs` against the documented ordering and identity rules. Do not add a tie-order requirement.
- [X] T014 [US2] After T004 and a reproduced, approved T012 regression, correct only the list feedback or initial-load submission guard that fails in `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor`. Keep the form editable, prevent writes until the initial request settles, and do not start a save in its completion path. Keep a failed post-commit refresh separate from a failed save. Serialize changes with T010, then rerun the create, provider, and list checks.

**Checkpoint**: Seeded and empty list cases can be verified independently of create-form changes. The pending-list behavior is verified for both successful and failed completion.

## Phase 5: User Story 3 - Retrieve and Read a Saved Question (Priority: P3)

**Goal**: Reopen the exact saved record through either route, including after a real Dashboard restart, without changing it or confusing absence with failure.

**Independent Test**: Begin with known saved records and their references. Open one via the list and directly after restarting the Dashboard against the same isolated SQL Server database. Verify unchanged text and date, then exercise a valid unknown reference and a separate failed retrieval.

### Tests for User Story 3

- [X] T015 [P] [US3] Reuse the exact-ID, unknown-ID, and retrieval error tests in `tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs` and `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs` for AC-007 through AC-009. Cover an unknown valid reference with another record present and verify that an injected retrieval failure stays distinct from absence; extend existing cases only where evidence is missing.
- [X] T016 [P] [US3] Cover AC-007 through AC-009 in `tests/Certus.E2ETests/Research/ManualResearchQuestionDetailTests.cs`: verify exact text and creation date, a valid missing reference, and a failed lookup after a known record. Hold an earlier response while switching references and arrange for that response to finish last; only the active reference's result or error may be shown. Control response timing without overlapping operations on the shared scoped context.
- [X] T017 [P] [US3] Run the real process-restart scenario in `specs/005-manual-research-questions/quickstart.md` against an isolated SQL Server database. Capture the saved references and field values, stop and restart the Dashboard using the same database, reopen each record from the list and by its original URL, and record unchanged values and full date/text readback (AC-007). Do not substitute an in-memory SQLite host restart.

### Implementation for User Story 3

- [X] T018 [US3] Retain exact-reference retrieval through `src/Certus.Application/Research/ResearchQuestionService.cs` and `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs`. Correct only a reproduced, approved T015–T017 regression at the responsible layer after T004. Serialize shared changes with T009, T010, and T013 and keep existing persistence and routes.
- [X] T019 [US3] Retain or, only on an approved failing T016 or T017 case, correct `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor` to show only the active reference, keep not-found and load-error states distinct, and preserve read-only date and text presentation. Coordinate shared changes with T010 and rerun T015–T017 after any change.

**Checkpoint**: Both read paths are independently verifiable from known records; durable restart results are recorded separately from automated in-memory results.

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Check the Release 1 presentation baseline and record acceptance and CI evidence for the completed slice.

- [X] T020 Run the LTR/RTL check from `specs/005-manual-research-questions/quickstart.md` with mixed English/Persian text. Record whether controls, feedback, navigation, and full detail remain usable in both directions without modifying stored values. If a gap warrants a UI fix, map and approve a failing test in `tests/Certus.E2ETests/Research/ManualResearchQuestionPresentationTests.cs` before T021.
- [X] T021 Only after an approved T020 regression fails, correct the smallest responsible part of `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor` or `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor` and rerun both directions. Do not introduce full translations, a language selector, or an app-wide layout redesign.
- [X] T022 Reconcile the Test Mapping started in T004 in `specs/005-manual-research-questions/spec.md` with the actual test files, methods, and separate manual evidence for AC-001 through AC-009. Record runtime results or outstanding checks in `specs/005-manual-research-questions/quickstart.md`, without treating planned or skipped checks as verified.

### Scoped coverage migration (Constitution v2.0.0)

The previous T023 release check is split into T023–T031. Complete these remaining tasks against the [scoped coverage contract](./contracts/scoped-coverage.md) and [validation guide](./quickstart.md#scoped-coverage-workflow-planned). T001–T022 and prior test evidence are preserved; the release gate is still open.

- [X] T023 [P] Add contract fixtures in `tests/Certus.CoverageVerifier.Tests/ScopedCoverageVerifierTests.cs` and `tests/Certus.CoverageVerifier.Tests/ProbeInventoryTests.cs` for complementary hits on the same line, exact branch identities, copied attachments, missing or inconsistent point sets, changed build/profile, and exact approved versus stale or unapproved exceptions. Include an uncovered eligible outcome that blocks the gate and a complete passing case. Obtain test approval and verify the expected failures before implementing verifier behavior.
- [X] T024 [P] Add the full-scope Coverlet profile in `coverage/scoped.runsettings` and an empty approved-exception ledger in `coverage/scoped-exceptions.json`. Emit native JSON and Cobertura for Domain, Application, and Infrastructure with the settings in the contract. Do not copy the historical migration filter, add generated-code or file globs, or use `MergeWith`; leave `coverage.runsettings` unchanged.
- [ ] T025 After T023 and T024, implement the pinned Coverlet 6.0.4 zero-hit inventory adapter and PE/PDB omission audit in `tools/Certus.CoverageVerifier/ProbeInventory.cs`; add the tooling and test projects to `Certus.slnx`. Generate the full inventory from disposable copies of the matching Release binaries independently of the submitted suite reports. Prove the adapter against the approved fixtures; block verification if authored points cannot be accounted for.
- [X] T026 Implement the contract in `tools/Certus.CoverageVerifier/ScopedCoverageVerifier.cs` and `tools/Certus.CoverageVerifier/Program.cs`. Require verified build, source, profile, and complete native line/branch identities. Combine matching positive hits, reject invalid evidence or stale, ambiguous, overlapping, or unapproved exceptions, and emit integer raw and adjusted counts, missed points, and applied exceptions per layer. Rerun the verifier fixtures before using it as a gate.

**Blocked at T025**: The inventory and verifier fixtures pass, but the pinned collector omits
production points with authored behavior. See the [production audit evidence](./quickstart.md#scoped-coverage-workflow-planned).
There is no verified production inventory for T027. Do not apply an exception or enable CI with this evidence.

- [ ] T027 Implement `tools/coverage/Invoke-ScopedCoverage.ps1` against the verified inventory and verifier. Capture one Release/net10.0 build and per-suite DLL/PDB hashes; run Domain, Application, Infrastructure, Integration, and Architecture in that order with no rebuild. Record each required primary JSON and test result in separate ignored `TestResults/coverage-gate/` run directories. Treat byte-identical attachment mirrors as copies, reject missing, ambiguous, failed, or skipped required evidence, and propagate the verifier's exit status.
- [ ] T028 Align `AGENTS.md`, `ARCHITECTURE_PLAN.md`, and `specs/README.md` with scoped coverage and update `.github/workflows/build.yml` to run the proven collection and verification workflow before Dashboard publish. Retain workflow triggers, restore/build, the relative order of the five required suites, and all NetArchTest rules. Confirm the CI SDK supports net10.0. Run the verifier fixtures as a separate tooling check and keep Component and E2E as separate feature checks.
- [ ] T029 Use `tools/coverage/Invoke-ScopedCoverage.ps1` with the empty ledger to capture initial raw misses. A valid diagnostic report that blocks on uncovered points is expected; missing inputs or inventory gaps must be resolved, not treated as exceptions. Classify reachable misses and candidate exceptions in `specs/005-manual-research-questions/quickstart.md`. Require exact scope, source fingerprint, rationale, evidence, and attributable reviewer approval before adding anything to `coverage/scoped-exceptions.json`. Do not inherit approval for migrations or exempt EF materializers by category.
- [ ] T030 Map remaining reachable misses to concrete test files and methods in `specs/005-manual-research-questions/quickstart.md` and cover them in the appropriate existing Domain, Application, Infrastructure, or Integration suites. Include persistence and EF materialization where applicable; obtain test approval before any production fix. Do not use an exception or an omitted probe in place of testing reachable behavior.
- [ ] T031 Run the final verification documented in `specs/005-manual-research-questions/quickstart.md` on one verified Release build. Confirm required suites and all NetArchTest rules pass, rerun the focused feature cases in `tests/Certus.E2ETests/Certus.E2ETests.csproj`, and verify separate direction-readiness and SQL Server restart evidence. Record per-layer raw and adjusted line and branch counts and applied approvals. Mark this task complete only when all three layers reach exactly 100% adjusted coverage and no required check is missing, skipped, or unverified.

## Dependencies & Execution Order

### Phase Dependencies

- Phase 1 can begin immediately. In Phase 2, T002 and T003 may proceed in parallel after T001. T004 follows T003; T005 follows T002–T004 and blocks story work.
- Once T005 is complete, each story may collect evidence independently using separate browser and data fixtures. The SQL Server restart exercise does not use the SQLite fixture.
- For each story, finalize the T004 mapping and approve tests before a conditional production fix. Run the tests first. Serialize changes to the shared Razor pages (T010 before T014 or T019), Application service (T009/T010 before T018), repository (T013 before T018), and any shared test files.
- Phase 6 follows all three story checkpoints. T020 precedes conditional T021; T022 records traceability. For the coverage migration, T023 and T024 can run together. Complete their test approval and profile before T025, then proceed T025 → T026 → T027 → T028 → T029 → T030 → T031. T029 requires reviewer approval before applying exceptions; T031 supplies final release evidence.

### User Story Dependencies

| Story | Blocking dependency | Independent starting point |
|---|---|---|
| US1 (P1) | Phase 2 | Empty isolated host with the existing direct workflow and a test-only save fault. |
| US2 (P2) | Phase 2 | Seeded older record, a fresh empty fixture, and a controllable initial list request; the existing create path supplies the new record. |
| US3 (P3) | Phase 2 | Known records and references in isolated storage; no new create/list implementation is required. |

### Within Each User Story

Reuse existing assertions first. Link actual tests to the affected acceptance criteria, obtain approval, and verify that any targeted regression fails for the expected reason before correcting production code. Rerun the relevant tests afterward. Passing evidence needs no production patch.

### Parallel Opportunities

Run the two governance checks separately. Within each story, existing service/storage checks and browser cases can run concurrently on distinct files and isolated fixtures. Coordinate cross-story work on shared pages, service, repository, and test files. For the remaining phase, prepare verifier fixtures (T023) alongside the collector profile and empty ledger (T024); neither changes the other's files.

## Parallel Example: User Story 1

Run T006 (lower-layer tests), T007 (create and manual retry), and T008 (provider isolation) using separate files and fixtures. Review and map their results before T009 or T010.

## Parallel Example: User Story 2

Run T011 (stored list and identity) alongside T012 (browser list, initial-load behavior, and refresh failure). Coordinate any fix after the failing tests establish which layer is responsible.

## Parallel Example: User Story 3

Run T015 (lookup and error contract), T016 (browser detail and response ordering), and T017 (process restart) with separate test stores.

## Implementation Strategy

### MVP First (User Story 1 Only)

Complete setup and the blocking prerequisites, then demonstrate exact save, accurate failure feedback, and manual retry without a provider. Reuse existing browse and detail routes for the provider check. Do not call the E1.1 slice complete at this checkpoint.

### Incremental Delivery

The save and retry, same-session list, and durable exact-reference checks are complete. Preserve their evidence and the approved fixes. The remaining increment is scoped release verification; do not expand application scope unless approved tests demonstrate a reachable gap that requires a fix.

### Parallel Team Strategy

Assign disjoint evidence tasks to separate reviewers or developers using isolated fixtures. Coordinate changes to shared code in the stated order. Prepare and approve traceability before any production change; reconcile final evidence after story verification.

## Notes

- T001–T022 retain their prior status and evidence, including the approved UI fixes and the SQL Server restart check.
- Historical Cobertura percentages are not a scoped result. Neither the amended constitution nor the ledger's existence approves specific exceptions or closes T031.
- A doc refresh does not complete a task, waive a constitution rule, or change reviewer-owned checklist markers.
