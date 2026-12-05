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
- [ ] T003 [P] Add both projects to `Certus.slnx` while keeping runtime project dependencies unchanged.
- [ ] T004 [P] Create source folders `tools/Certus.BacklogImporter/{Models,Parsing,Validation,Discovery,GitHub,Import,Reporting,YAML}/` and test folders `tests/Certus.BacklogImporter.Tests/{Validation,Discovery,Import,GitHub,Reporting}/`.
- [ ] T005 Create `tools/Certus.BacklogImporter/Program.cs` with `preview` and `apply` command parsing plus exit-code mapping from `specs/004-backlog-importer/contracts/importer-cli.md`.

**Checkpoint**: Projects, folders, dependencies, and CLI entry point exist.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Implement shared models, interfaces, YAML parsing, validation primitives, and reporting needed by every story.

**CRITICAL**: No user-story work begins until this phase is complete.

- [ ] T006 [P] Write failing model/enum tests for `BacklogDocument`, `BacklogItem`, `StableIdentityMarker`, `ImportPlanItem`, `GitHubIssue`, `GitHubEnvironment`, and `ImporterOperationMetadata` in `tests/Certus.BacklogImporter.Tests/Models/ModelTests.cs`.
- [ ] T007 [P] Implement shared models and enums in `tools/Certus.BacklogImporter/Models/` using `data-model.md`: `BacklogDocument.SchemaVersion`, `BacklogDocument.Product`, `BacklogDocument.Items`, `BacklogItem.Id`, `BacklogItem.Type`, `BacklogItem.Title`, `BacklogItem.Description`, `BacklogItem.Priority`, `BacklogItem.Scope`, `BacklogItem.Status`, `BacklogItem.Parent`, `BacklogItem.Dependencies`, `BacklogItem.Source`, `BacklogItem.GitHub.IssueNumber`, `StableIdentityMarker` exact marker form, `ImporterOperationMetadata` allowed states, `ImportPlanItem.Item`, `ImportPlanItem.Classification`, `ImportPlanItem.ExistingIssue`, `ImportPlanItem.Operations`, `ImportPlanItem.FailureCause`, `GitHubIssue.NodeId`, `GitHubIssue.DatabaseId`, `GitHubIssue.RestIssueId`, `GitHubIssue.Number`, `GitHubIssue.Title`, `GitHubIssue.Body`, `GitHubIssue.IssueTypeId`, `GitHubIssue.IssueFieldValues`, `GitHubEnvironment.RepositoryId`, `GitHubEnvironment.ProjectId`, `GitHubEnvironment.StatusFieldId`, `GitHubEnvironment.StatusOptions`, `GitHubEnvironment.IssueTypeIds`, `GitHubEnvironment.NativePriorityFieldId`, and `GitHubEnvironment.NativePriorityOptions`.
- [ ] T008 [P] Write failing YAML parser tests for supported block-style input, unknown fields, item aliases, malformed scalar representations, and UTF-8/line-ending preservation in `tests/Certus.BacklogImporter.Tests/Validation/YamlParsingTests.cs`.
- [ ] T009 Implement typed YamlDotNet parsing and source-preserving YAML loading in `tools/Certus.BacklogImporter/Parsing/BacklogYamlParser.cs`.
- [ ] T010 [P] Write failing structural validator tests for all item and document constraint scopes in `tests/Certus.BacklogImporter.Tests/Validation/StructuralValidationTests.cs`.
- [ ] T011 Implement complete structural validation in `tools/Certus.BacklogImporter/Validation/BacklogValidator.cs` using `data-model.md` constraints for `BacklogDocument`, `BacklogItem`, and the canonical Issue-mapping rules.
- [ ] T012 [P] Write failing marker and importer-metadata parser tests in `tests/Certus.BacklogImporter.Tests/Discovery/MarkerMetadataTests.cs`.
- [ ] T013 Implement exact marker formatting/discovery and delimited importer metadata parsing/updating in `tools/Certus.BacklogImporter/Discovery/StableIdentityMarker.cs` and `tools/Certus.BacklogImporter/Discovery/ImporterMetadata.cs`.
- [ ] T014 [P] Define the YAML persistence boundary and GitHub operation interfaces in `tools/Certus.BacklogImporter/YAML/IBacklogWriter.cs` and `tools/Certus.BacklogImporter/GitHub/IGitHubClient.cs`.
- [ ] T015 Implement the terminal report model and renderer for all six classifications, counts, failure causes, and Issue links in `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.

**Checkpoint**: Shared parsing, models, validation, exact identity, metadata primitives, boundaries, and reporting are ready.

---

## Phase 3: User Story 1 - Preview the Approved Backlog Transfer (Priority: P1) MVP

**Goal**: Produce a complete non-mutating plan for every backlog item.

**Independent Test**: Run preview with valid and invalid YAML; verify GitHub/YAML state remains unchanged and every item receives `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID`.

### Tests for User Story 1

- [ ] T016 [P] [US1] Write preview tests proving no GitHub or YAML mutation and correct exit codes in `tests/Certus.BacklogImporter.Tests/Import/PreviewTests.cs`.
- [ ] T017 [P] [US1] Write discovery tests for exact marker reuse, title mismatch rejection, duplicate markers, and zero-match creation eligibility in `tests/Certus.BacklogImporter.Tests/Discovery/DiscoveryTests.cs`.
- [ ] T018 [P] [US1] Write CLI contract tests for preview defaults and `--backlog`, `--repository`, and `--project` overrides in `tests/Certus.BacklogImporter.Tests/Import/CliContractTests.cs`.

### Implementation for User Story 1

- [ ] T019 [US1] Implement read-only GitHub discovery for exact markers and mapped Issue validation in `tools/Certus.BacklogImporter/Discovery/BacklogDiscovery.cs`.
- [ ] T020 [US1] Implement the non-mutating preview plan and structural/item-result assembly in `tools/Certus.BacklogImporter/Import/PreviewPlanner.cs`.
- [ ] T021 [US1] Wire the `preview` command in `tools/Certus.BacklogImporter/Program.cs` to return contract exit codes 0, 2, or 3 and render the report through `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.
- [ ] T022 [US1] Ensure preview performs no calls through mutating `IGitHubClient` or `IBacklogWriter` methods and emit the completed plan through `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.

**Checkpoint**: US1 preview is complete and independently non-mutating.

---

## Phase 4: User Story 2 - Apply with Explicit Confirmation (Priority: P1)

**Goal**: Apply only an accepted plan, in Epic-first order, with independent-item failure isolation.

**Independent Test**: Reject and accept interactive confirmation, verify reject performs no writes, Epics precede Features, ordinary dependency failures do not skip items, and parent failures skip Features.

### Tests for User Story 2

- [ ] T023 [P] [US2] Write confirmation tests that reject EOF and every response except the documented affirmative response in `tests/Certus.BacklogImporter.Tests/Import/ApplyConfirmationTests.cs`.
- [ ] T024 [P] [US2] Write Epic-before-Feature and parent/ordinary-dependency ordering tests in `tests/Certus.BacklogImporter.Tests/Import/ImportOrderingTests.cs`.
- [ ] T025 [P] [US2] Write independent-failure and terminal-report tests in `tests/Certus.BacklogImporter.Tests/Reporting/TerminalReportTests.cs`.

### Implementation for User Story 2

- [ ] T026 [US2] Implement explicit confirmation prompting with no non-interactive bypass in `tools/Certus.BacklogImporter/Import/ApplyCommand.cs`.
- [ ] T027 [US2] Implement Epic-first, parent-aware import ordering in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T028 [US2] Implement creation and independent-operation processing for valid items in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T029 [US2] Implement `SKIPPED` Feature handling for invalid, failed, or unavailable parent Epics while preserving ordinary dependency semantics in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T030 [US2] Wire `apply` exit codes 0, 1, 2, 3, and 4 in `tools/Certus.BacklogImporter/Program.cs` according to `specs/004-backlog-importer/contracts/importer-cli.md`.
- [ ] T031 [US2] Emit every item exactly once with a terminal `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID` result in `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`.

**Checkpoint**: US2 apply requires explicit confirmation and processes valid items safely in the required order.

---

## Phase 5: User Story 3 - Recover and Remain Idempotent (Priority: P1)

**Goal**: Reuse exact-marker Issues and resume only demonstrably safe incomplete operations.

**Independent Test**: Repeat apply after full, partial, mapped-mismatch, deleted-mapped, metadata-malformed, or metadata-ambiguous outcomes and verify duplicate/resume/conflict behavior.

### Tests for User Story 3

- [ ] T032 [P] [US3] Write rerun, duplicate-marker, mapped-marker-mismatch, and deleted-mapped-Issue tests in `tests/Certus.BacklogImporter.Tests/Discovery/IdempotencyTests.cs`.
- [ ] T033 [P] [US3] Write independent Issue Type/Priority metadata recovery tests in `tests/Certus.BacklogImporter.Tests/Import/OperationRecoveryTests.cs`.
- [ ] T034 [P] [US3] Write YAML Issue-number persistence tests for comments, ordering, line endings, quotes, aliases, duplicate keys, and atomic sibling replacement in `tests/Certus.BacklogImporter.Tests/Import/YamlPersistenceTests.cs`.
- [ ] T035 [P] [US3] Write manual-content and metadata-conflict preservation tests in `tests/Certus.BacklogImporter.Tests/Discovery/ConflictTests.cs`.

### Implementation for User Story 3

- [ ] T036 [US3] Implement atomic source-preserving `github.issue_number` replacement in `tools/Certus.BacklogImporter/YAML/BacklogWriter.cs`, citing `data-model.md: BacklogItem.GitHub.IssueNumber` and rejecting unsupported scalar representations.
- [ ] T037 [US3] Implement immediate Issue-number persistence after confirmed creation in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T038 [US3] Implement metadata block parsing and per-operation updates for `issue_created`, `issue_type`, `native_priority`, `project_membership`, `project_status`, and `parent_relationship` in `tools/Certus.BacklogImporter/Discovery/ImporterMetadata.cs`.
- [ ] T039 [US3] Implement live-state checks and safe resume/conflict decisions for pending native-field operations in `tools/Certus.BacklogImporter/Import/OperationRecovery.cs`.
- [ ] T040 [US3] Preserve existing titles, descriptions, body text outside the metadata block, and completed operations across reruns in `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`.
- [ ] T041 [US3] Report ambiguous mapped Issues, malformed metadata, and unsafe overwrites as `CONFLICT` in `tools/Certus.BacklogImporter/Discovery/ConflictClassifier.cs`.

**Checkpoint**: US3 reruns reuse exact identities and only complete or safely resume incomplete operations.

---

## Phase 6: User Story 4 - Validate and Map Every Backlog Item (Priority: P2)

**Goal**: Validate the complete YAML and GitHub environment before writes, then map every approved field and relationship.

**Independent Test**: Supply structural/item errors and missing prerequisites; verify structural and preflight outcomes stop writes, while invalid items remain isolated and valid fields/relationships are configured.

### Tests for User Story 4

- [ ] T042 [P] [US4] Expand structural-validation tests to cover duplicate IDs, unsupported type/schema, required text, priority, scope, status, parent/dependency, cycles, and mapping errors in `tests/Certus.BacklogImporter.Tests/Validation/StructuralValidationTests.cs`.
- [ ] T043 [P] [US4] Write item-level invalidation versus structural-failure tests in `tests/Certus.BacklogImporter.Tests/Validation/ItemValidationTests.cs`.
- [ ] T044 [P] [US4] Write GitHub environment preflight tests for authentication, repository, Project, Issue Types, native Priority, Status options, and Sub-issues capability in `tests/Certus.BacklogImporter.Tests/GitHub/PreflightTests.cs`.
- [ ] T045 [P] [US4] Write native field, Project membership/Status, and Sub-issues payload tests in `tests/Certus.BacklogImporter.Tests/GitHub/FieldRelationshipTests.cs`.

### Implementation for User Story 4

- [ ] T046 [US4] Complete item-level validation and structural-validation result separation in `tools/Certus.BacklogImporter/Validation/BacklogValidator.cs`, citing `data-model.md: BacklogDocument.SchemaVersion`, `BacklogDocument.Product`, `BacklogDocument.Items`, `BacklogItem.Id`, `BacklogItem.Type`, `BacklogItem.Title`, `BacklogItem.Description`, `BacklogItem.Priority`, `BacklogItem.Scope`, `BacklogItem.Status`, `BacklogItem.Parent`, `BacklogItem.Dependencies`, and `BacklogItem.GitHub.IssueNumber`.
- [ ] T047 [US4] Implement `gh api`-based GitHub read and mutation boundaries in `tools/Certus.BacklogImporter/GitHub/GitHubClient.cs`, including REST and GraphQL command construction.
- [ ] T048 [US4] Implement read-only preflight for repository, Project, native Issue Types, native Priority field/options, Project Status options, permissions, and Sub-issues capability in `tools/Certus.BacklogImporter/GitHub/Preflight.cs`.
- [ ] T049 [US4] Implement Issue creation body mapping for stable marker, description, dependencies, scope, and Sources in `tools/Certus.BacklogImporter/Import/IssueMapper.cs`.
- [ ] T050 [US4] Implement native Issue Type and native Priority operations independently in `tools/Certus.BacklogImporter/GitHub/NativeFieldOperations.cs`.
- [ ] T051 [US4] Implement Project item addition and exact Status option updates in `tools/Certus.BacklogImporter/GitHub/ProjectOperations.cs`.
- [ ] T052 [US4] Implement official Epic-to-Feature Sub-issues operations using parent Issue number and child REST database ID in `tools/Certus.BacklogImporter/GitHub/SubIssueOperations.cs`, citing `data-model.md: GitHubIssue.NodeId`, `GitHubIssue.DatabaseId`, `GitHubIssue.RestIssueId`, `GitHubIssue.Number`, and `ImporterOperationMetadata.parent_relationship`.
- [ ] T053 [US4] Implement a null-priority path that leaves native Priority unset and records independent metadata in `tools/Certus.BacklogImporter/GitHub/NativeFieldOperations.cs`.
- [ ] T054 [US4] Implement changed-YAML-versus-existing-GitHub difference reporting without rewriting manual content in `tools/Certus.BacklogImporter/Discovery/ConflictClassifier.cs`.

**Checkpoint**: US4 validation/preflight and GitHub field/relationship mapping are complete.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Finish documentation, usability, and release validation.

- [ ] T055 [P] Add importer usage and permissions documentation to `tools/Certus.BacklogImporter/README.md`.
- [ ] T056 [P] Add or update solution/build documentation for importer restore/build/test commands in `README.md` and `specs/004-backlog-importer/quickstart.md`.
- [ ] T057 Run formatting and analyzers for `tools/Certus.BacklogImporter/` and `tests/Certus.BacklogImporter.Tests/`.
- [ ] T058 Run `dotnet build tools/Certus.BacklogImporter/Certus.BacklogImporter.csproj` and `dotnet test tests/Certus.BacklogImporter.Tests/`.
- [ ] T059 Execute preview and apply validation scenarios from `specs/004-backlog-importer/quickstart.md`, including no-write preview and rejected confirmation.
- [ ] T060 Verify generated terminal reports, exit codes, and every backlog item classification against `specs/004-backlog-importer/contracts/importer-cli.md`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; can start immediately.
- **Foundational (Phase 2)**: Depends on Setup completion and blocks every user story.
- **User Story 1 (Phase 3)**: Depends on Foundational; supplies the MVP preview.
- **User Story 2 (Phase 4)**: Depends on Foundational and shares preview planning from US1.
- **User Story 3 (Phase 5)**: Depends on Foundational plus apply orchestration; can be developed after US2 planning.
- **User Story 4 (Phase 6)**: Depends on Foundational; provides environment and field implementation used by US1-US3.
- **Polish (Phase 7)**: Depends on all selected stories being complete.

### User Story Dependencies

- **US1**: No dependency on US2-US4 implementation; uses the foundational parser/discovery/preflight boundaries.
- **US2**: Requires US1 planning output and US4 GitHub operations.
- **US3**: Requires US2 orchestration and US1 exact discovery.
- **US4**: Independently testable after Foundational, but its preflight and field operations are consumed by US2 and US3.

### Within Each User Story

- Tests are written before implementation and must fail for the intended missing behavior.
- Models and boundaries precede services.
- Discovery/parsing precedes preview.
- Preflight precedes the first apply mutation.
- Core import operations precede recovery and reporting integration.

## Parallel Opportunities

- Setup project, test-project, solution, and folder tasks marked `[P]` can run in parallel.
- Foundational model, parser, validator, metadata, and boundary tasks marked `[P]` can run independently before integration.
- US1, US2, US3, and US4 test tasks within each phase are parallelizable because they target separate test files.
- [P] implementation tasks in different source files can proceed in parallel once shared interfaces exist.
- Different user stories can proceed in parallel after Foundational if their test and source file ownership is coordinated.

## Parallel Example: User Story 1

```bash
# Write independent US1 test files together:
T016 PreviewTests.cs
T017 DiscoveryTests.cs
T018 CliContractTests.cs

# After shared foundations exist, implement separate US1 files:
T019 BacklogDiscovery.cs
T020 PreviewPlanner.cs
T021 and T022 then integrate Program.cs and reporting
```

## Parallel Example: User Story 3

```bash
# Write independent recovery test files together:
T032 IdempotencyTests.cs
T033 OperationRecoveryTests.cs
T034 YamlPersistenceTests.cs
T035 ConflictTests.cs

# Implement separate persistence, recovery, and conflict source files:
T036 BacklogWriter.cs
T038 ImporterMetadata.cs
T039 OperationRecovery.cs
T041 ConflictClassifier.cs
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup.
2. Complete Phase 2: Foundational.
3. Complete Phase 3: User Story 1 preview.
4. **STOP and VALIDATE**: Run preview tests and confirm no GitHub/YAML mutation.
5. Deploy/demo preview only if ready.

### Incremental Delivery

1. Complete Setup and Foundational.
2. Add US1 Preview.
3. Add US4 Validation and GitHub prerequisites.
4. Add US2 Confirmed Apply.
5. Add US3 Recovery and Idempotency.
6. Finish cross-cutting reporting and polish.

### Parallel Team Strategy

1. One workstream completes Setup and Foundational.
2. After Foundational: Developer A owns US1 preview; Developer B owns US4 validation/preflight/field operations; Developer C owns US2 apply orchestration.
3. US3 recovery begins after exact discovery and apply orchestration stabilize.
4. Polish only after the selected stories pass their independent test criteria.

---

## Notes

- [P] tasks = different files and no dependency on incomplete tasks in the same phase.
- [US1], [US2], [US3], and [US4] labels appear only in user-story phases.
- Each task includes an exact file path.
- Canonical field constraints cite `data-model.md` and exact `Entity.field` names in implementation tasks.
- Verify tests fail before implementation and commit after each task or logical group.
