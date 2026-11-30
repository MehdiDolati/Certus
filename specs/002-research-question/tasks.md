---
description: "Task list for implementing Create and View a Research Question"
---

# Tasks: Create and View a Research Question

**Input**: Design documents from `/specs/002-research-question/`

**Prerequisites**: plan.md (required), spec.md (required), research.md, data-model.md, quickstart.md

**Tests**: Test tasks ARE included. This is a spec-driven, test-first feature. Acceptance scenarios must have automated tests written before implementation, as required by the Certus Constitution.

**Organization**: Tasks are grouped by user story so each story can be implemented and verified independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2)
- Include exact file paths in descriptions

## Path Conventions

Certus uses a layered modular-monolith structure:

- Domain: `src/Certus.Domain/`
- Application: `src/Certus.Application/`
- Infrastructure: `src/Certus.Infrastructure/`
- Dashboard: `src/Certus.Dashboard/`
- Tests: `tests/Certus.*.Tests/` and `tests/Certus.IntegrationTests/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare the feature-specific test and source areas before implementation

- [x] T001 Create `tests/Certus.Domain.Tests/Research/` for Research aggregate tests
- [x] T002 [P] Create `tests/Certus.Application.Tests/Research/` for Research application-service tests
- [x] T003 [P] Create `tests/Certus.Infrastructure.Tests/Persistence/Research/` for Research repository and EF mapping tests
- [x] T004 [P] Create `tests/Certus.IntegrationTests/Research/` for end-to-end persistence and restart-durability tests
- [x] T005 [P] Create `tests/Certus.ComponentTests/Research/` for create, list, detail, empty, and failure-state component tests

---

## Phase 2: Foundational (Blocking Primitives)

**Purpose**: Add the shared Research domain, repository, application, persistence, and DI contracts required by both user stories

**Tests for Foundational Primitives ⚠️ (write FIRST, ensure they FAIL before implementation)**

- [x] T006 [P] Write domain tests in `tests/Certus.Domain.Tests/Research/ResearchQuestionTests.cs` for null, empty, and whitespace-only rejection; exact text preservation; distinct `Guid` identity; and UTC creation timestamp (FR-002, FR-003, FR-009, FR-010)
- [x] T007 [P] Write application tests in `tests/Certus.Application.Tests/Research/ResearchQuestionServiceTests.cs` for create/list/get DTO behavior and persistence-failure propagation (FR-003, FR-004, FR-005, FR-008)
- [x] T008 [P] Write infrastructure tests in `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs` for EF add, get-by-id, get-all, duplicate text, newest-first ordering, and exact text round trips (FR-006, FR-009, FR-010, FR-011)

**Domain and Repository Implementation**

- [x] T009 [P] Create `src/Certus.Domain/Research/Aggregates/ResearchQuestion.cs` with a stable identity, UTC creation timestamp, private parameterless EF constructor, and validation that rejects only null/empty/whitespace text while preserving valid text exactly
- [x] T010 [P] Create `src/Certus.Domain/Research/Repositories/IResearchQuestionRepository.cs` with `GetAllAsync`, `GetByIdAsync`, `AddAsync`, and `SaveChangesAsync` operations
- [x] T011 Create `src/Certus.Infrastructure/Persistence/Configurations/ResearchQuestionConfiguration.cs` to map `Id`, required plain-text question text, and required UTC creation timestamp without trimming or a unique text index
- [x] T012 Create `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchQuestionRepository.cs` implementing `IResearchQuestionRepository` with `AsNoTracking` reads, newest-first repository ordering, and wrapping recognized EF/database save and retrieval failures in `ResearchQuestionPersistenceException` while preserving the underlying exception
- [x] T013 Add the `ResearchQuestion` `DbSet` and `using` declarations to `src/Certus.Infrastructure/Persistence/CertusDbContext.cs`
- [x] T014 Register `IResearchQuestionRepository` in `src/Certus.Infrastructure/DependencyInjection.cs`

**Application Implementation**

- [x] T015 [P] Create `src/Certus.Application/Research/DTOs/ResearchQuestionDto.cs` containing `Id`, `QuestionText`, and `CreatedAt`
- [x] T016 [P] Create `src/Certus.Application/Research/Exceptions/ResearchQuestionPersistenceException.cs` to represent save/retrieval failures while preserving the underlying exception
- [x] T017 Create `src/Certus.Application/Research/IResearchQuestionService.cs` with create, list, and get operations
- [x] T018 Create `src/Certus.Application/Research/ResearchQuestionService.cs` to validate input, create the domain aggregate, call the repository, map DTOs, and surface persistence failures without success-shaped fallbacks
- [x] T019 Register `IResearchQuestionService` in `src/Certus.Dashboard/Program.cs`

**Database Migration**

- [x] T020 Generate and add the EF Core SQL Server migration and model snapshot for the Research question table under `src/Certus.Infrastructure/Migrations/`

**Checkpoint**: Foundational domain, application, repository, mapping, DI, and migration primitives are ready for both user stories.

---

## Phase 3: User Story 1 - Create a Research Question (Priority: P1) 🎯 MVP

**Goal**: A solo researcher can submit a valid plain-text question, receive success, and preserve the exact submitted text.

**Independent Test**: Submit a non-empty question, confirm success and a distinct saved record, reject empty input, preserve leading/trailing whitespace, and show a persistence failure without success.

**Maps to**: FR-001, FR-002, FR-003, FR-008, FR-009, FR-010; AC-001 through AC-004; SC-001 and SC-004

### Tests for User Story 1 ⚠️ (write FIRST, ensure they FAIL before implementation)

- [x] T021 [P] [US1] Write `ResearchQuestionCreate_ValidQuestion_Should_ShowSuccessAndSavedRecord` in `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` covering valid text, success feedback, and list availability (US1/AC-001, FR-001, FR-003, SC-001)
- [x] T022 [P] [US1] Write `ResearchQuestionCreate_EmptyOrWhitespace_Should_RequireQuestion` in `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` covering empty and whitespace-only submissions and no record creation (US1/AC-002, FR-002, SC-004)
- [x] T023 [P] [US1] Write `ResearchQuestionCreate_SaveFailure_Should_ShowFailureWithoutSuccess` in `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` covering visible persistence failure and no success confirmation (US1/AC-003, FR-008)
- [x] T024 [P] [US1] Write `ResearchQuestionCreate_PreservedWhitespace_Should_RemainExact` in `tests/Certus.ComponentTests/Research/ResearchQuestionCreateTests.cs` covering leading/trailing whitespace, line breaks, and non-ASCII text after save and view (US1/AC-004, FR-010)

### Implementation for User Story 1

- [x] T025 [US1] Create `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor` for `@page "/research/questions"` with a plain-text question input and required/non-whitespace validation
- [x] T026 [US1] Add create submission handling to `ResearchQuestions.razor` that calls `IResearchQuestionService.CreateAsync`, preserves exact text, and refreshes the question list only after successful persistence
- [x] T027 [US1] Add success and operation-specific save-failure feedback to `ResearchQuestions.razor` without displaying success when persistence fails
- [x] T028 [US1] Prevent duplicate submissions while a create operation is in progress and preserve sequential scoped-DbContext usage

**Checkpoint**: US1 is independently functional: valid questions can be created and exact text is retained while invalid and failed submissions remain unsuccessful.

---

## Phase 4: User Story 2 - Find and View a Saved Research Question (Priority: P2)

**Goal**: A solo researcher can find saved questions, open an exact question/detail view, and retain records across application restarts.

**Independent Test**: Render the list and detail routes with saved questions, verify newest-first and readable text, verify empty state, verify exact full text and creation date, and verify duplicate identity and restart durability.

**Maps to**: FR-004, FR-005, FR-006, FR-007, FR-008, FR-009, FR-011; AC-001 through AC-006 in US2; SC-002, SC-003, and SC-005

### Tests for User Story 2 ⚠️ (write FIRST, ensure they FAIL before implementation)

- [x] T029 [P] [US2] Write `ResearchQuestionList_WithSavedQuestions_Should_ShowReadableItems` in `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` covering list rendering and links to individual questions (US2/AC-001, FR-004)
- [x] T030 [P] [US2] Write `ResearchQuestionDetail_SavedQuestion_Should_ShowTextAndCreationDate` in `tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs` covering complete text and creation date (US2/AC-002, FR-005)
- [x] T031 [P] [US2] Write `ResearchQuestionList_NoSavedQuestions_Should_ShowEmptyState` in `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` covering the no-questions explanation and a way to begin (US2/AC-004, FR-007, SC-005)
- [x] T032 [P] [US2] Write `ResearchQuestionList_NewestFirst_Should_OrderByCreationTime` in `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` covering descending creation timestamp ordering (US2/AC-005, FR-011)
- [x] T033 [P] [US2] Write `ResearchQuestionDetail_LineBreaksAndUnicode_Should_RemainIntact` in `tests/Certus.ComponentTests/Research/ResearchQuestionDetailTests.cs` covering multiline text and non-ASCII characters (US2/AC-006, FR-010)
- [x] T034 [P] [US2] Write `ResearchQuestionList_RetrievalFailure_Should_ShowFailureNotEmptySuccess` in `tests/Certus.ComponentTests/Research/ResearchQuestionListTests.cs` covering visible retrieval failure and no misleading empty state (FR-008)
- [x] T035 [P] [US2] Write `ResearchQuestionIntegration_HostRestart_Should_PreserveSavedQuestion` and related duplicate-text/newest-first integration tests in `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs` for a Dashboard host restart using a shared SQLite connection, separate identities, and newest-first retrieval (US2/AC-003 and AC-005, FR-006, FR-009, FR-011)

### Implementation for User Story 2

- [x] T036 [US2] Implement saved-question loading and readable newest-first rendering in `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor`
- [x] T037 [US2] Add links or route actions from each list item to `/research/questions/{id}` in `src/Certus.Dashboard/Components/Pages/ResearchQuestions.razor`
- [x] T038 [US2] Add a clear empty state to `ResearchQuestions.razor` with instructions for creating the first question
- [x] T039 [US2] Create `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor` for `@page "/research/questions/{Id:guid}"` to render complete question text and the creation date
- [x] T040 [US2] Add retrieval-failure and not-found handling to `ResearchQuestionDetail.razor` without presenting unsuccessful retrieval as success or a valid question
- [x] T041 [US2] Add a retrieval-failure state to `ResearchQuestions.razor` that does not use the empty-state success fallback
- [x] T042 [US2] Add a `Research` entry to `src/Certus.Dashboard/Components/Layout/NavMenu.razor` linking to `/research/questions`

**Checkpoint**: US1 and US2 both work: questions can be created, listed newest-first, opened, and remain available after restart.

---

## Phase 5: Infrastructure, Architecture, and Integration Validation

**Purpose**: Verify cross-layer behavior and all repository/clean-architecture constraints

- [x] T043 Add EF mapping verification to `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchQuestionRepositoryTests.cs` for primary key, required text, required creation timestamp, and no unique text constraint
- [x] T044 [P] Add architecture tests in `tests/Certus.ArchitectureTests/DependencyRuleTests.cs` verifying Research implementation types do not reference another bounded context, other contexts do not depend on Research implementation types, and SharedKernel does not depend on Research
- [x] T045 [P] Add a shared-SQLite integration fixture in `tests/Certus.IntegrationTests/Research/ResearchQuestionIntegrationTests.cs` that keeps one open connection for the test lifetime and uses `EnsureCreated`
- [x] T046 Verify the generated SQL Server migration and model snapshot in `src/Certus.Infrastructure/Migrations/`, add the migration smoke check to `specs/002-research-question/quickstart.md`, and document that existing startup migration behavior is preserved

---

## Phase 6: Polish and Cross-Cutting Concerns

**Purpose**: Final verification, documentation, and feature readiness

- [x] T047 Run the focused Domain test command from `specs/002-research-question/quickstart.md`
- [x] T048 [P] Run the focused Application test command from `specs/002-research-question/quickstart.md`
- [x] T049 [P] Run the focused Infrastructure and Integration test commands from `specs/002-research-question/quickstart.md`
- [x] T050 [P] Run the focused Component test command from `specs/002-research-question/quickstart.md`
- [x] T051 [P] Run the focused Architecture test command from `specs/002-research-question/quickstart.md`
- [x] T052 Run the required CI test sequence from `specs/002-research-question/quickstart.md`: Domain, Application, Infrastructure, Integration, and Architecture
- [ ] T053 Perform the manual end-to-end smoke check in `specs/002-research-question/quickstart.md`, including restart durability and save/retrieval failure states (blocked: local SQL Server is stopped and could not be started due to service permissions; Docker daemon is unavailable)
- [x] T054 Review `specs/002-research-question/spec.md` and `specs/002-research-question/tasks.md` for acceptance/test traceability before implementation handoff

---

## Dependencies and Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; establishes test/source folders.
- **Foundational (Phase 2)**: Depends on Setup; blocks both user stories.
- **User Story 1 (Phase 3)**: Depends on Foundational; can proceed before US2.
- **User Story 2 (Phase 4)**: Depends on Foundational; can proceed independently of US1 implementation after the shared primitives exist.
- **Infrastructure, Architecture, and Integration Validation (Phase 5)**: Depends on Phases 2-4.
- **Polish (Phase 6)**: Depends on all implementation and validation phases.

### User Story Independence

- **US1 - Create**: Requires Foundational only. It does not require US2 list/detail implementation.
- **US2 - Find/View**: Requires Foundational only. It does not require US1 UI implementation if pre-existing test records are used.

### Parallel Opportunities

- T001-T005 setup folders can run in parallel.
- T006-T008 test tasks can run in parallel.
- T009-T010 domain/repository contract tasks can run in parallel.
- T015-T016 DTO and exception tasks can run in parallel.
- T021-T024 US1 test tasks can run in parallel.
- T029-T035 US2 test tasks can run in parallel.
- T044-T045 architecture and integration fixture tasks can run in parallel.
- T047-T051 focused validation commands can run in parallel once implementation is complete.

---

## Implementation Strategy

### MVP First (US1 only)

1. Complete Phase 1: Setup.
2. Complete Phase 2: Foundational domain/application/persistence primitives.
3. Complete Phase 3: US1 create workflow and tests.
4. Stop and validate US1 independently.
5. Proceed to US2 only after US1 passes.

### Incremental Delivery

1. Deliver US1 as the smallest durable research artifact.
2. Add US2 list/detail/restart durability.
3. Complete architecture, integration, and CI validation.
4. Run manual smoke verification and stop with no extra scope.
