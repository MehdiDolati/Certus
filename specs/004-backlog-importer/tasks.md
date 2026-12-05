# Tasks: GitHub Backlog Importer

**Input**: Design documents from `/specs/004-backlog-importer/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/importer-cli.md

**Tests**: The approved specification requires automated coverage for validation, discovery, import ordering, idempotency, recovery, field operations, and preflight.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3)
- Include exact file paths in descriptions

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Create the standalone importer and test projects without changing Certus runtime projects.

- [ ] T001 Create the console project at `tools/Certus.BacklogImporter/Certus.BacklogImporter.csproj` targeting `net10.0` with YamlDotNet.
- [ ] T002 [P] Create the xUnit test project at `tests/Certus.BacklogImporter.Tests/Certus.BacklogImporter.Tests.csproj` with FluentAssertions and Moq.
- [ ] T003 Add both projects to `Certus.slnx` only after T001 and T002 exist, while keeping runtime project dependencies unchanged.
- [ ] T004 [P] Create source folders `tools/Certus.BacklogImporter/{Models,Parsing,Validation,Discovery,GitHub,Import,Reporting,YAML}/` and test folders `tests/Certus.BacklogImporter.Tests/{Models,Validation,Discovery,Import,GitHub,Reporting}/`.
- [ ] T005 Create only the minimal executable CLI skeleton and command dispatch in `tools/Certus.BacklogImporter/Program.cs`; actual Preview/Apply behavior, contract validation, confirmation, and exit-code handling remain in their test-first US1/US2 implementation tasks.

**Checkpoint**: Projects, folders, dependencies, and CLI entry point exist.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Implement shared models, YAML parsing, structural and item validation, identity metadata, read-only GitHub access, and reporting needed before Preview.

**CRITICAL**: No user-story work begins until this phase is complete.

- [ ] T006 [P] Write failing model/enum tests for `BacklogDocument`, `BacklogItem`, `StableIdentityMarker`, `ImportPlanItem`, `GitHubIssue`, `GitHubEnvironment`, and `ImporterOperationMetadata` in `tests/Certus.BacklogImporter.Tests/Models/ModelTests.cs`.
- [ ] T007 Implement shared models and enums in `tools/Certus.BacklogImporter/Models/` using `data-model.md`: `BacklogDocument.SchemaVersion`, `BacklogDocument.Product`, `BacklogDocument.Items`, `BacklogItem.Id`, `BacklogItem.Type`, `BacklogItem.Title`, `BacklogItem.Description`, `BacklogItem.Priority`, `BacklogItem.Scope`, `BacklogItem.Status`, `BacklogItem.Parent`, `BacklogItem.Dependencies`, `BacklogItem.Source`, `BacklogItem.GitHub.IssueNumber`, `StableIdentityMarker` exact marker form, `ImporterOperationMetadata` allowed states, `ImportPlanItem.Item`, `ImportPlanItem.Classification`, `ImportPlanItem.ExistingIssue`, `ImportPlanItem.Operations`, `ImportPlanItem.FailureCause`, `GitHubIssue.NodeId`, `GitHubIssue.DatabaseId`, `GitHubIssue.RestIssueId`, `GitHubIssue.Number`, `GitHubIssue.Title`, `GitHubIssue.Body`, `GitHubIssue.IssueTypeId`, `GitHubIssue.IssueFieldValues`, `GitHubEnvironment.RepositoryId`, `GitHubEnvironment.ProjectId`, `GitHubEnvironment.StatusFieldId`, `GitHubEnvironment.StatusOptions`, `GitHubEnvironment.IssueTypeIds`, `GitHubEnvironment.NativePriorityFieldId`, and `GitHubEnvironment.NativePriorityOptions`.
- [ ] T008 [P] Write failing YAML parser tests for supported block-style input, unknown fields, item aliases, malformed scalar representations, and UTF-8/line-ending preservation in `tests/Certus.BacklogImporter.Tests/Validation/YamlParsingTests.cs`.
- [ ] T009 Implement typed YamlDotNet parsing and source-preserving YAML loading in `tools/Certus.BacklogImporter/Parsing/BacklogYamlParser.cs`.
- [ ] T010 [P] Write failing validation tests in `tests/Certus.BacklogImporter.Tests/Validation/StructuralValidationTests.cs` for complete-document constraints and in `tests/Certus.BacklogImporter.Tests/Validation/ItemValidationTests.cs` for item-level invalidation.
- [ ] T011 Implement complete structural validation and item-level validation separation in `tools/Certus.BacklogImporter/Validation/BacklogValidator.cs`, citing `data-model.md: BacklogDocument.SchemaVersion`, `BacklogDocument.Product`, `BacklogDocument.Items`, `BacklogItem.Id`, `BacklogItem.Type`, `BacklogItem.Title`, `BacklogItem.Description`, `BacklogItem.Priority`, `BacklogItem.Scope`, `BacklogItem.Status`, `BacklogItem.Parent`, `BacklogItem.Dependencies`, and `BacklogItem.GitHub.IssueNumber`.
- [ ] T012 [P] Write failing marker and importer-metadata parser tests in `tests/Certus.BacklogImporter.Tests/Discovery/MarkerMetadataTests.cs`.
- [ ] T013 Implement exact marker formatting/discovery and delimited importer metadata parsing/updating in `tools/Certus.BacklogImporter/Discovery/StableIdentityMarker.cs` and `tools/Certus.BacklogImporter/Discovery/ImporterMetadata.cs`.
- [ ] T014 [P] Write failing tests for the read-only GitHub boundary and environment discovery in `tests/Certus.BacklogImporter.Tests/GitHub/ReadClientTests.cs`.
- [ ] T015 Define read-only GitHub interfaces in `tools/Certus.BacklogImporter/GitHub/IGitHubReadClient.cs`, covering authenticated identity, repository access, Issue lookup/search, Project and field discovery, native Issue Type discovery, native Priority discovery, and Sub-issues state reads.
- [ ] T016 Implement the read-only `gh api` client in `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs`, using REST and GraphQL only for read operations required by Preview and preflight.
- [ ] T017 [P] Write failing foundational terminal-report tests in `tests/Certus.BacklogImporter.Tests/Reporting/TerminalReportTests.cs` for the report model and rendering of all six classifications, counts, failure causes, and Issue links.
- [ ] T018 Implement the terminal report model and renderer in `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.

**Checkpoint**: Shared parsing, validation, exact identity, metadata primitives, read-only GitHub access, and reporting are ready.

---

## Phase 3: User Story 1 - Preview the Approved Backlog Transfer (Priority: P1) 🎯 MVP

**Goal**: Produce a complete non-mutating plan for every backlog item.

**Independent Test**: Run Preview with valid and invalid YAML; verify GitHub/YAML state remains unchanged and every item receives `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID`.

### Tests for User Story 1

- [ ] T019 [P] [US1] Write Preview tests proving no GitHub or YAML mutation and correct exit codes in `tests/Certus.BacklogImporter.Tests/Import/PreviewTests.cs`.
- [ ] T020 [P] [US1] Write discovery tests for exact marker reuse, title mismatch rejection, duplicate markers, mapped-marker mismatch, and zero-match creation eligibility in `tests/Certus.BacklogImporter.Tests/Discovery/DiscoveryTests.cs`.
- [ ] T021 [P] [US1] Write CLI contract tests for Preview defaults and `--backlog`, `--repository`, and `--project` overrides in `tests/Certus.BacklogImporter.Tests/Import/CliContractTests.cs`.

### Implementation for User Story 1

- [ ] T022 [US1] Implement read-only GitHub discovery for exact markers and mapped Issue validation in `tools/Certus.BacklogImporter/Discovery/BacklogDiscovery.cs` using `IGitHubReadClient` established in T015-T016.
- [ ] T023 [US1] Implement the non-mutating Preview plan and structural/item-result assembly in `tools/Certus.BacklogImporter/Import/PreviewPlanner.cs`.
- [ ] T024 [US1] Wire the `preview` command in `tools/Certus.BacklogImporter/Program.cs` to return contract exit codes 0, 2, or 3 and render the report through `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.
- [ ] T025 [US1] Ensure Preview invokes only read methods on `IGitHubReadClient` and no `IBacklogWriter` or GitHub mutation methods, and emit the completed plan through `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.

**Checkpoint**: US1 Preview is complete and independently non-mutating.

---

## Phase 4: User Story 4 - GitHub Environment and Mapping (Priority: P2)

**Goal**: Validate and map GitHub preflight and mutation capabilities before Apply, while preserving exact parent/dependency semantics.

**Independent Test**: Supply structural or item errors and missing prerequisites; verify structural/preflight failures stop writes, invalid items remain isolated, valid fields/relationships are configured, and ordinary dependency failures do not skip items.

### Tests for User Story 4

- [ ] T026 [P] [US4] Write GitHub environment preflight tests for authentication, repository, Project, Issue Types, native Priority, Status options, permissions, and Sub-issues capability in `tests/Certus.BacklogImporter.Tests/GitHub/PreflightTests.cs`.
- [ ] T027 [P] [US4] Write native field, Project membership/Status, and Sub-issues payload tests in `tests/Certus.BacklogImporter.Tests/GitHub/FieldRelationshipTests.cs`.
- [ ] T028 [P] [US4] Write IssueMapper tests for stable marker, description, dependencies, scope, and Sources mapping in `tests/Certus.BacklogImporter.Tests/Import/IssueMapperTests.cs`.
- [ ] T029 [P] [US4] Write parent-state tests for invalid, unavailable, or failed required parent Epics in `tests/Certus.BacklogImporter.Tests/Import/ParentDependencyTests.cs`; keep separate from US2 Orchestrator classification.
- [ ] T030 [P] [US4] Write ConflictClassifier tests in `tests/Certus.BacklogImporter.Tests/Discovery/ConflictTests.cs` for YAML-versus-GitHub differences, manual content preservation, ambiguous mapped Issues, malformed metadata, and unsafe overwrite conflicts.

### Implementation for User Story 4

- [ ] T031 [US4] Define GitHub mutation boundaries and YAML persistence boundaries in `tools/Certus.BacklogImporter/GitHub/IGitHubMutationClient.cs` and `tools/Certus.BacklogImporter/YAML/IBacklogWriter.cs`.
- [ ] T032 [US4] Implement `gh api`-based GitHub mutation operations in `tools/Certus.BacklogImporter/GitHub/GitHubMutationClient.cs`, including REST Issue/body/native-field/Sub-issues operations and GraphQL Project operations.
- [ ] T033 [US4] Implement read-only preflight for repository, Project, native Issue Types, native Priority field/options, Project Status options, permissions, and Sub-issues capability in `tools/Certus.BacklogImporter/GitHub/Preflight.cs`, using read-only discovery established before Preview.
- [ ] T034 [US4] Implement Issue creation body mapping for stable marker, description, dependencies, scope, and Sources in `tools/Certus.BacklogImporter/Import/IssueMapper.cs`.
- [ ] T035 [US4] Implement native Issue Type and native Priority operations independently in `tools/Certus.BacklogImporter/GitHub/NativeFieldOperations.cs`.
- [ ] T036 [US4] Implement Project item addition and exact Status option updates in `tools/Certus.BacklogImporter/GitHub/ProjectOperations.cs`.
- [ ] T037 [US4] Implement official Epic-to-Feature Sub-issues operations using parent Issue number and child REST database ID in `tools/Certus.BacklogImporter/GitHub/SubIssueOperations.cs`, citing `data-model.md: GitHubIssue.NodeId`, `GitHubIssue.DatabaseId`, `GitHubIssue.RestIssueId`, `GitHubIssue.Number`, and `ImporterOperationMetadata.parent_relationship`.
- [ ] T038 [US4] Implement a null-priority path that leaves native Priority unset and records independent metadata in `tools/Certus.BacklogImporter/GitHub/NativeFieldOperations.cs`.
- [ ] T039 [US4] Implement changed-YAML-versus-existing-GitHub difference reporting and conflict preservation in `tools/Certus.BacklogImporter/Discovery/ConflictClassifier.cs`, including manual content preservation, ambiguous mapped Issues, malformed metadata, and unsafe overwrite conflicts.
- [ ] T040 [US4] Implement only the reusable parent-state information/capability in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs` so US2 can determine whether a required Epic is invalid, unavailable, or failed; do not implement the Feature SKIPPED decision in US4.

**Checkpoint**: US4 preflight and mutation capabilities are testable and complete before Apply.

---

## Phase 5: User Story 2 - Apply the Backlog with Explicit Confirmation (Priority: P1)

**Goal**: Apply only an accepted plan, in Epic-first order, with independent-item failure isolation and parent-only skip semantics.

**Independent Test**: Reject and accept interactive confirmation; verify rejection performs no writes, Epics precede Features, invalid/unavailable/failed parent Epics skip their Features, an invalid Feature affects no other Feature, and ordinary dependency failures do not skip items.

### Tests for User Story 2

- [ ] T041 [P] [US2] Write confirmation tests that reject EOF and every response except the documented affirmative response in `tests/Certus.BacklogImporter.Tests/Import/ApplyConfirmationTests.cs`.
- [ ] T042 [P] [US2] Write Epic-before-Feature and independent-failure ordering tests in `tests/Certus.BacklogImporter.Tests/Import/ImportOrderingTests.cs`.
- [ ] T043 [P] [US2] Write parent-only SKIPPED tests in `tests/Certus.BacklogImporter.Tests/Import/ParentDependencyTests.cs` covering invalid/unavailable/failed required parent Epics, invalid Features, and ordinary dependency failures.
- [ ] T044 [P] [US2] Write Apply-specific report completeness tests in `tests/Certus.BacklogImporter.Tests/Reporting/TerminalReportTests.cs` for item outcomes and exit-code integration, without repeating foundational model/rendering assertions.

### Implementation for User Story 2

- [ ] T045 [US2] Implement explicit confirmation prompting with no non-interactive bypass in `tools/Certus.BacklogImporter/Import/ApplyCommand.cs`.
- [ ] T046 [US2] Implement Epic-first, parent-aware import ordering in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T047 [US2] Implement creation and independent-operation processing for valid items using the mutation boundaries from T031-T032.
- [ ] T048 [US2] Implement independent item failure handling and the actual parent-only `SKIPPED` Feature decision in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`: a Feature is SKIPPED only when its required Epic is invalid, unavailable, or failed; an invalid Feature or ordinary dependency failure never skips another Feature.
- [ ] T049 [US2] Wire `apply` exit codes 0, 1, 2, 3, and 4 in `tools/Certus.BacklogImporter/Program.cs` according to `specs/004-backlog-importer/contracts/importer-cli.md`.
- [ ] T050 [US2] Emit every item exactly once with a terminal `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID` result in `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.

**Checkpoint**: US2 Apply requires explicit confirmation and processes valid items safely in the required order.

---

## Phase 6: User Story 3 - Recover and Remain Idempotent (Priority: P1)

**Goal**: Reuse exact-marker Issues and resume only demonstrably safe incomplete operations.

**Independent Test**: Repeat Apply after full, partial, mapped-mismatch, deleted-mapped, metadata-malformed, or metadata-ambiguous outcomes and verify duplicate/resume/conflict behavior.

### Tests for User Story 3

- [ ] T051 [P] [US3] Write rerun, duplicate-marker, mapped-marker-mismatch, and deleted-mapped-Issue tests in `tests/Certus.BacklogImporter.Tests/Discovery/IdempotencyTests.cs`.
- [ ] T052 [P] [US3] Write independent Issue Type/Priority metadata recovery tests in `tests/Certus.BacklogImporter.Tests/Import/OperationRecoveryTests.cs`.
- [ ] T053 [P] [US3] Write YAML Issue-number persistence tests for comments, ordering, line endings, quotes, aliases, duplicate keys, and atomic sibling replacement in `tests/Certus.BacklogImporter.Tests/Import/YamlPersistenceTests.cs`.
- [ ] T054 [P] [US3] Write immediate Issue-number persistence tests in `tests/Certus.BacklogImporter.Tests/Import/ImportOrchestratorTests.cs` verifying that a successful GitHub Issue creation persists the number immediately and that failed Issue creation persists no number.
- [ ] T055 [P] [US3] Write rerun content-preservation tests in `tests/Certus.BacklogImporter.Tests/Import/ImportOrchestratorTests.cs` verifying that existing Issue titles, descriptions, manually edited body content outside the metadata block, and completed operations remain unchanged during reruns.

### Implementation for User Story 3

- [ ] T056 [US3] Implement atomic source-preserving `github.issue_number` replacement in `tools/Certus.BacklogImporter/YAML/BacklogWriter.cs`, citing `data-model.md: BacklogItem.GitHub.IssueNumber` and rejecting unsupported scalar representations.
- [ ] T057 [US3] Implement immediate Issue-number persistence after confirmed creation in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T058 [US3] Implement metadata block parsing and per-operation updates for `issue_created`, `issue_type`, `native_priority`, `project_membership`, `project_status`, and `parent_relationship` in `tools/Certus.BacklogImporter/Discovery/ImporterMetadata.cs`.
- [ ] T059 [US3] Implement live-state checks and safe resume/conflict decisions for pending native-field operations in `tools/Certus.BacklogImporter/Import/OperationRecovery.cs`.
- [ ] T060 [US3] Preserve existing titles, descriptions, body text outside the metadata block, and completed operations across reruns in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.

**Checkpoint**: US3 reruns reuse exact identities and only complete or safely resume incomplete operations.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Finish documentation, usability, and release validation.

- [ ] T061 [P] Add importer usage and permissions documentation to `tools/Certus.BacklogImporter/README.md`.
- [ ] T062 [P] Add or update solution/build documentation for importer restore/build/test commands in `README.md` and `specs/004-backlog-importer/quickstart.md`.
- [ ] T063 Run formatting and analyzers for `tools/Certus.BacklogImporter/` and `tests/Certus.BacklogImporter.Tests/`.
- [ ] T064 Run `dotnet build tools/Certus.BacklogImporter/Certus.BacklogImporter.csproj` and `dotnet test tests/Certus.BacklogImporter.Tests/`.
- [ ] T065 Execute Preview and Apply validation scenarios from `specs/004-backlog-importer/quickstart.md`, including no-write Preview and rejected confirmation.
- [ ] T066 Verify generated terminal reports, exit codes, and every backlog item classification against `specs/004-backlog-importer/contracts/importer-cli.md`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; can start immediately.
- **Foundational (Phase 2)**: Depends on Setup completion and blocks all user stories.
- **User Story 1 Preview (Phase 3)**: Depends on Foundational, including the read-only GitHub client and read discovery capabilities.
- **User Story 4 Environment and Mapping (Phase 4)**: Depends on Foundational and Preview; completes preflight and mutation capabilities required before Apply.
- **User Story 2 Apply (Phase 5)**: Depends on US1 Preview planning and the completed US4 preflight/mutation capabilities.
- **User Story 3 Recovery (Phase 6)**: Depends on US1 discovery, US4 mutation/recovery boundaries, and US2 Apply orchestration.
- **Polish (Phase 7)**: Depends on all selected stories being complete.

### User Story Dependencies

- **US1**: Uses foundational read-only GitHub access for repository, Issue, Project, field, and environment reads.
- **US4**: Builds tested mutation capabilities and preflight on the read-only client established in Foundational.
- **US2**: Cannot start until US1 supplies the plan shape and US4 supplies tested preflight and mutation operations.
- **US3**: Requires exact discovery, Apply orchestration, mutation operations, metadata parsing, and YAML persistence.

### Within Each User Story

- Tests are written and scheduled before implementation for every capability.
- Models and boundaries precede services.
- Discovery and parsing precede Preview.
- US4 preflight precedes the first Apply mutation.
- Core import operations precede recovery integration.

## Parallel Opportunities

- T002 and T004 are independent after T001 establishes the source layout? T002 and T004 can run in parallel; T003 depends on T001 and T002.
- Foundational model, YAML, marker, read-client, and reporting tests and implementation tasks are parallelizable only when different files and shared interfaces are already available.
- US1 tests T019-T021 can run in parallel.
- US4 tests T026-T030 can run in parallel, but all precede T031-T040.
- US2 tests T041-T044 can run in parallel, but all precede T045-T050.
- US3 tests T051-T055 can run in parallel, but all precede T056-T060.
- Polish documentation tasks T061-T062 can run in parallel.

## Parallel Example: User Story 1

```bash
# Write independent US1 test files together:
T019 PreviewTests.cs
T020 DiscoveryTests.cs
T021 CliContractTests.cs

# Then implement discovery and Preview sequentially after the tests:
T022 BacklogDiscovery.cs
T023 PreviewPlanner.cs
T024 Program.cs
T025 Preview mutation-safety verification
```

## Parallel Example: User Story 4

```bash
# Write independent US4 test files together:
T026 PreflightTests.cs
T027 FieldRelationshipTests.cs
T028 ParentDependencyTests.cs

# Then implement boundaries and tested capabilities:
T031-T040 in dependency order
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup.
2. Complete Phase 2: Foundational, including read-only GitHub access.
3. Complete Phase 3: User Story 1 Preview.
4. **STOP and VALIDATE**: Run Preview tests and confirm no GitHub/YAML mutation.
5. Deploy/demo Preview only if ready.

### Incremental Delivery

1. Complete Setup and Foundational.
2. Add US1 Preview with foundational read-only GitHub access.
3. Add US4 GitHub Environment and Mapping, including tested preflight and mutation capabilities.
4. Add US2 Confirmed Apply.
5. Add US3 Recovery and Idempotency.
6. Finish cross-cutting reporting and polish.

### Parallel Team Strategy

1. One workstream completes Setup and Foundational.
2. After Foundational: Developer A owns US1 Preview, while another workstream reviews and completes read-only GitHub integration tests.
3. After US1: Developer B completes US4 preflight and mutation capabilities.
4. Only after US4 is complete: Developer C implements US2 Apply.
5. Developer C or another workstream completes US3 Recovery after Apply and US4 stabilize.
6. Polish begins after selected stories pass their independent test criteria.

---

## Notes

- [P] tasks = different files and no dependencies on incomplete tasks in the same phase.
- [US1], [US2], [US3], and [US4] labels appear only in user-story phases.
- Each task includes an exact file path.
- Canonical field constraints cite `data-model.md` and exact `Entity.field` names in implementation tasks.
- Verify tests fail before implementation and commit after each task or logical group.
