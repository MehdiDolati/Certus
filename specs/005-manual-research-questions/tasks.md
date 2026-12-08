---
description: "Verification and implementation tasks for Manual Research Questions"
---

# Tasks: Manual Research Questions

**Input**: Design documents from `specs/005-manual-research-questions/`

**Prerequisites**: [Plan](./plan.md), [specification](./spec.md), [research](./research.md), [data model](./data-model.md), [Dashboard contract](./contracts/dashboard-research-questions.md), and [quickstart](./quickstart.md).

**Tests**: Reuse the existing tests mapped in the research notes. Add evidence only where coverage is missing. Before changing production code, obtain approval for the acceptance regression and demonstrate that it fails for the expected reason. If all relevant checks pass, leave the existing implementation in place.

**Organization**: Tasks are grouped by user story. E1.1 uses the existing `002` workflow; it adds no production schema, project, route, or provider integration.

## Format: `[ID] [P?] [Story?] Description`

- **[P]**: Can run alongside the other identified tasks after their prerequisites, without shared-file conflicts.
- **[Story]**: US1, US2, or US3. Setup, foundational, and cross-cutting tasks are not story-labelled.

## Path Conventions

File paths in tasks are repository-root-relative. Files named as new test files are additions to the existing `Certus.E2ETests` project, not new projects or dependencies.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Reuse the existing .NET 10 solution and establish a baseline before changing anything.

- [ ] T001 Restore and build `Certus.slnx` using the repository build commands. Run the focused baseline in `specs/005-manual-research-questions/quickstart.md` in CI order and record the result there. Keep the current Component results diagnostic while T002 is unresolved; do not count them as compliance evidence.

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Resolve the known governance and requirements gates, then prepare controlled tests for the three stories.

- [ ] T002 [P] Verify that a separately reviewed change has restored the constitution-required bUnit 1.35.x pin in `tests/Certus.ComponentTests/Certus.ComponentTests.csproj` and that the compatible fixtures pass. Record the evidence and recheck the gate in `specs/005-manual-research-questions/plan.md`. Leave this task open until the fix is present on the branch; do not change the pin or constitution as part of E1.1.
- [ ] T003 [P] Get reviewer decisions on CHK011 (failed-save draft and retry) and CHK012 (submission while the initial list request is pending) in `specs/005-manual-research-questions/checklists/manual-workflow.md`. Record agreed outcomes and affected acceptance scenarios, or explicit exclusions, in `specs/005-manual-research-questions/spec.md`; have the reviewer reconcile those decisions and the spec-only assessment in `specs/005-manual-research-questions/checklists/requirements.md`. Do not mark reviewer-owned items complete without approval or treat runtime checks as already passed.
- [ ] T004 After T002 and T003, create `tests/Certus.E2ETests/Research/ManualResearchQuestionBrowserFixture.cs` using the existing .NET 10 test-host and Playwright dependencies. Run the real Dashboard on loopback under `Testing` with an isolated, open SQLite connection for the fixture lifetime and `EnsureCreated`. Add test-only controls for save/list/detail failures and delays plus a recording fail-if-called provider adapter. Retain a stock unconfigured mode, use synthetic data, and fail the test on setup errors instead of silently skipping. Do not use bUnit, a live provider, or a shared database for these cases.

**Checkpoint**: T002 and T003 remain open as of task generation. Do not start story implementation until the constitution gate and checklist decisions are resolved and the isolated fixture is ready.

## Phase 3: User Story 1 - Save an Already Formulated Question (Priority: P1) MVP

**Goal**: Save only valid researcher-supplied text, preserve the submitted value, and report the actual save outcome without involving a provider.

**Independent Test**: In an empty isolated host, submit the quickstart's mixed-language sample and observe one confirmed record with the exact text, stable reference, and UTC creation time. Try empty and whitespace-only input and an injected pre-commit failure; neither may be confirmed as a save. Exercise the existing read paths in the provider check without requiring new US2 or US3 work.

### Tests for User Story 1

- [ ] T005 [P] [US1] Run the existing exact-text, identity, UTC, invalid submission, and failed save cases for AC-001 through AC-003 in `tests/Certus.Domain.Tests/Research/ResearchQuestionTests.cs`, `tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs`, `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs`, and `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs`. Reuse the fresh-scope UTC assertion and extend these fixtures only for missing approved coverage.
- [ ] T006 [P] [US1] Add the create scenarios for AC-001 through AC-003 in `tests/Certus.E2ETests/Research/ManualResearchQuestionCreateTests.cs`. Compare the submitted field value and saved text exactly; require the save confirmation only after persistence. Assert that empty and whitespace-only submissions add no record and that a pre-commit failure produces a save error, applying the approved T003 draft/retry decision.
- [ ] T007 [P] [US1] Add AC-004 in `tests/Certus.E2ETests/Research/ManualResearchQuestionProviderIndependenceTests.cs`: complete create, list, retrieve by reference, and view with stock unconfigured wiring and with the configured failing test adapter from T004. Assert zero provider invocations and no captured question text, with unrelated external browser assets blocked and no assisted-refinement action.

### Implementation for User Story 1

- [ ] T008 [US1] Verify and reuse the current save path in `src/Certus.Domain/Research/Aggregates/ResearchQuestion.cs`, `src/Certus.Application/Research/ResearchQuestionService.cs`, and `src/Certus.Infrastructure/Persistence/Configurations/ResearchQuestionConfiguration.cs`, using the canonical definitions of [`ResearchQuestion.Id`](./data-model.md#researchquestion), [`ResearchQuestion.QuestionText`](./data-model.md#researchquestion), and [`ResearchQuestion.CreatedAt`](./data-model.md#researchquestion). After T005–T007, correct only a demonstrated, approved save-path regression; keep the existing mapping and migration when the evidence passes.
- [ ] T009 [US1] Retain the existing form in `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor`; if an approved T006 or T007 case reproduces a create-form or manual provider-boundary failure, correct the responsible form behavior without changing the direct/assisted boundary. Rerun T005–T007 after any change.

**Checkpoint**: A researcher can independently save a valid question, receive accurate validation and save feedback, and use the existing direct path without a provider.

## Phase 4: User Story 2 - Browse Saved Questions (Priority: P2)

**Goal**: Show newly saved questions in the same session, preserve distinct entries for identical wording, and distinguish an empty list from a failed list request.

**Independent Test**: Start with one older record and add a second record with the same text. Both must be separately selectable in newest-first order and unchanged by reads. In a fresh empty host, the list explains how to begin; an injected list failure is not an empty result.

### Tests for User Story 2

- [ ] T010 [P] [US2] Reuse the duplicate/order fixture in `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs` for AC-005. Confirm separate stable references using distinct creation times and compare records before and after the query without relying on tracked instances. Extend the existing test only if that evidence is missing.
- [ ] T011 [P] [US2] Add AC-005, AC-006, and the list branch of AC-009 in `tests/Certus.E2ETests/Research/ManualResearchQuestionListTests.cs`. Verify same-session ordering and separate detail links, empty guidance, and committed-save confirmation alongside a failed refresh. Hold the initial list operation pending, apply the T003 submission decision, and assert no overlapping operations on the shared scoped context.

### Implementation for User Story 2

- [ ] T012 [US2] Retain or, only on an approved failing T010 case, correct the read-only list query in `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs` against the documented ordering and identity rules. Do not add a tie-order requirement.
- [ ] T013 [US2] Retain or, only on an approved failing T011 case, correct the list, refresh feedback, or submission sequencing in `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor`. Serialize any changes to this file with T009. Preserve sequential awaits and rerun both the create and list checks.

**Checkpoint**: The list can be verified with seeded data independently of the create-form work and accurately separates a successful save from a failed refresh.

## Phase 5: User Story 3 - Retrieve and Read a Saved Question (Priority: P3)

**Goal**: Reopen the exact saved record through either route, including after a real Dashboard restart, without changing it or confusing absence with a failure.

**Independent Test**: Begin with known saved records and their references. Open one via the list and directly after restarting the Dashboard against the same isolated SQL Server database. Verify unchanged text and date, then exercise a valid unknown reference and a separate failed retrieval.

### Tests for User Story 3

- [ ] T014 [P] [US3] Reuse the exact-ID, unknown-ID, and retrieval error tests in `tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs` and `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs` for AC-007 through AC-009. Cover an unknown valid reference with another record present and verify that an injected retrieval failure stays distinct from absence; extend existing cases only where evidence is missing.
- [ ] T015 [P] [US3] Add the detail behavior for AC-007 through AC-009 in `tests/Certus.E2ETests/Research/ManualResearchQuestionDetailTests.cs`: verify exact text and creation date, a valid missing reference, and a failed lookup after a known record. Delay an earlier detail response while selecting another reference, then release it; only the active reference's result may be shown, and shared context operations must not overlap.
- [ ] T016 [P] [US3] Run the real process-restart scenario in `specs/005-manual-research-questions/quickstart.md` against an isolated SQL Server database. Capture the saved references and field values, stop and restart the Dashboard using the same database, reopen each record from the list and by its original URL, and record unchanged values and full date/text readback (AC-007). Do not substitute an in-memory SQLite host restart.

### Implementation for User Story 3

- [ ] T017 [US3] Retain the existing exact-reference retrieval through `src/Certus.Application/Research/ResearchQuestionService.cs` and `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs`; only correct a reproduced, approved T014–T016 regression at the layer responsible. Serialize repository changes with T012 and keep existing persistence and routes.
- [ ] T018 [US3] Retain or, only on an approved failing T015 or T016 case, correct `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor` to display only the active reference, keep not-found and load-error states distinct, and preserve read-only date and text presentation. Rerun T014–T016 after any change.

**Checkpoint**: Both read paths are independently verifiable from known records; durable restart results are recorded separately from automated in-memory results.

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Check the Release 1 presentation baseline and record acceptance and CI evidence for the completed slice.

- [ ] T019 Run the LTR/RTL check from `specs/005-manual-research-questions/quickstart.md` with mixed English/Persian text. Record whether controls, feedback, navigation, and full detail remain usable in both directions without modifying stored values. If a gap warrants a UI fix, reproduce it in an approved failing test in `tests/Certus.E2ETests/Research/ManualResearchQuestionPresentationTests.cs` before T020.
- [ ] T020 Only after an approved T019 regression fails, correct the smallest responsible part of `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor` or `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor` and rerun both directions. Do not introduce full translations, a language selector, or an app-wide layout redesign.
- [ ] T021 Add the Test Mapping table in `specs/005-manual-research-questions/spec.md` for AC-001 through AC-009 using the actual test files and methods, and separately identify manual validation such as process restart. Distinguish planned or skipped checks from verified evidence.
- [ ] T022 Run the full Domain, Application, Infrastructure, Integration, and Architecture suites in the order in `specs/005-manual-research-questions/quickstart.md`. Use `coverage.runsettings` for the required Domain/Application/Infrastructure coverage and verify the full NetArchTest rule suite. On the final revision, rerun the feature cases in `tests/Certus.E2ETests/Certus.E2ETests.csproj`, including provider isolation, and verify the separate SQL Server restart and direction-readiness evidence. Record failures or skips without declaring acceptance complete if any required check remains unverified.

## Dependencies & Execution Order

### Phase Dependencies

- Phase 1 can begin immediately. In Phase 2, T002 and T003 may proceed in parallel after T001; both block T004 and all story work.
- Once T004 is complete, each story may collect evidence independently. Use separate browser/DB fixtures; do not execute concurrent operations against the same scoped context.
- Run each story's tests before its conditional implementation tasks. Serialize `ResearchQuestions.razor` changes (T009 before T013) and shared repository changes (T012 before T017) when both are needed. Also serialize any cross-story edits to existing test files.
- Phase 6 follows the three story checkpoints. T019 precedes conditional T020; T021 records the resulting test mapping, and T022 is the final verification gate.

### User Story Dependencies

| Story | Blocking dependency | Independent starting point |
|---|---|---|
| US1 (P1) | Phase 2 | Empty isolated host with the existing direct workflow. |
| US2 (P2) | Phase 2 | Seeded older record and a fresh empty fixture; the existing create path supplies the new record. |
| US3 (P3) | Phase 2 | Known records and references in isolated storage; no new create/list implementation is required. |

### Within Each User Story

Reuse existing assertions first. Add and approve missing regressions before making any targeted fix. Verify the expected failure on unchanged code before a fix, then rerun the affected tests. A passing baseline with sufficient evidence needs no production patch.

### Parallel Opportunities

Run the two governance checks separately. Within each story, existing service/storage checks and isolated browser tests can run concurrently when they do not edit the same files; the SQL Server restart exercise is separate from the loopback SQLite cases. Coordinate cross-story work on the shared page, repository, and existing fixtures.

## Parallel Example: User Story 1

Run T005 (existing lower-layer tests), T006 (create browser tests), and T007 (provider isolation) using separate files and fixtures. Review the results together before T008 or T009.

## Parallel Example: User Story 2

Run T010 (stored list/identity evidence) alongside T011 (browser list, refresh failure, and pending-list behavior). Coordinate any required fixes after the tests establish which layer is responsible.

## Parallel Example: User Story 3

Run T014 (lookup and error contract), T015 (browser detail and response timing), and T016 (process restart) with separate test stores. The SQL Server process test does not depend on the SQLite browser fixture.

## Implementation Strategy

### MVP First (User Story 1 Only)

Complete setup and the blocking prerequisites, then demonstrate a direct save with exact text and accurate error states. Use the existing browse and detail paths for the provider-independence check. Do not call the E1.1 slice complete at this checkpoint.

### Incremental Delivery

Verify save, then same-session browsing, then durable exact-reference retrieval. After each story, retain the current implementation unless the test evidence requires a correction. Finish with presentation and CI checks before declaring E1.1 complete.

### Parallel Team Strategy

Assign disjoint evidence tasks to separate reviewers or developers using isolated fixtures. Coordinate changes to shared code in the stated order; complete the final mapping and verification only after the story results are known.

## Notes

- The two plausible UI timing issues are not reproduced defects until the controlled tests fail.
- The planning run and diagnostic Component results do not substitute for the required provider, browser, SQL Server restart, and CI evidence.
- Unresolved prerequisite tasks remain unchecked; a task document is not approval to bypass a constitution or reviewer gate.
