---
description: "Implementation tasks for agent-assisted research intake"
---

# Tasks: Agent-Assisted Research Idea Refinement

**Input**: Design documents from `specs/003-agent-assisted-research-intake/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [data-model.md](./data-model.md), [research.md](./research.md), [quickstart.md](./quickstart.md)

**Tests**: Test tasks are included because the feature specification maps every acceptance criterion to tests and the Constitution requires test-first implementation.

**Organization**: Tasks are grouped by the single P1 user story to keep the end-to-end conversation workflow independently testable.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel because it touches different files and has no dependency on incomplete tasks.
- **[Story]**: User-story traceability label; setup, foundational, and polish tasks do not use a story label.
- Every task names the file or files to create, update, or validate.

## Phase 1: Setup

**Purpose**: Define and test the default storage-root contract before adding feature configuration.

- [X] T001 [P] Add failing configuration tests for AC-019 and AC-021 in `tests/Certus.Infrastructure.Tests/Research/ResearchIntakeConfigurationTests.cs`: verify missing/blank configuration fails clearly and the default `AppData/research-intake` resolves against the Dashboard content root; verify the expected initial failures before adding the default or options validation.

---

## Phase 2: Foundational

**Purpose**: Establish configuration and integration boundaries required by the conversation workflow.

**Checkpoint**: Complete these boundaries before implementing the user story.

- **Foundational test-first and approval gate**: Write T001 and T002 from AC-019, AC-021, AC-014, and AC-015; verify their expected initial failures and obtain explicit test approval before starting T003, T004, or T005. T002 is an API-contract test: missing contract types are its initial compile-time red; cancellation behavior is tested at the service boundary in T009.
- [X] T002 [P] Add provider-boundary API-contract tests for AC-014 and AC-015 in `tests/Certus.Application.Tests/Research/QuestionFormulationPortTests.cs`: `QuestionFormulationPort_Request_Should_IncludeForexContext`, `QuestionFormulationPort_Request_Should_SeparateSharedContextFromInstructions`; verify the expected missing-contract compile failure before defining the production ports and DTOs, then run the assertions once T005 defines those contracts.
- [X] T003 [P] Set `ResearchIntake:StorageRoot` to `AppData/research-intake` (resolved relative to the Dashboard content root) in `src/Certus.Dashboard/appsettings.json`.
- [X] T004 Bind `ResearchIntake` configuration to an options type, resolve relative `StorageRoot` values against `IHostEnvironment.ContentRootPath` using cross-platform path APIs, and validate missing/blank configuration in `src/Certus.Infrastructure/Research/ResearchIntakeOptions.cs` and `src/Certus.Infrastructure/DependencyInjection.cs`; make T001 pass and report invalid configuration without a silent fallback.
- [X] T005 [P] Define provider-neutral agent and shared-context ports plus typed turn/result DTOs in `src/Certus.Application/Research/Ports/IQuestionFormulationAgent.cs`, `src/Certus.Application/Research/Ports/IResearchSharedContextProcessor.cs`, `src/Certus.Application/Research/DTOs/QuestionFormulationRequest.cs`, `src/Certus.Application/Research/DTOs/QuestionFormulationResult.cs`, `src/Certus.Application/Research/DTOs/QuestionFormulationDraft.cs`, `src/Certus.Application/Research/DTOs/ResearchSharedContextDto.cs`, and `src/Certus.Application/Research/DTOs/ResearchMarketContext.cs`; include `Forex` on every request, keep explicitly selected shared context in a distinct untrusted-data field, propagate cancellation, and make T002 pass.

---

## Phase 3: User Story 1 - Formulate Research Questions with an Agent (Priority: P1) 🎯 MVP

**Goal**: Let a solo researcher discuss an idea in a durable standalone or question-linked conversation, share explicitly selected text files or URLs, receive clarification or formulation proposals, and individually approve artifacts without overwriting the source question.

**Independent Test**: Start a standalone and a question-linked conversation, submit an idea and supported context, answer a clarification, and verify either complete reviewable formulation proposals or a retained not-worth-pursuing recommendation. Approve one proposal and reject another; verify only the approved proposal becomes an artifact, the source question remains unchanged, and conversation data survives reload/restart.

### Tests for User Story 1

> Write these tests first and verify they fail for the expected reasons. Use fakes for the agent and HTTP responses; do not call a live provider or external URL.

**Test-first and approval gate**: Write T006–T016 from the acceptance criteria; review and approve all tests before implementation, and verify expected red results for every test before T017–T037. T016 must fail because the new Research aggregate types are absent, then pass after their implementation while verifying architecture boundaries. `[P]` markers on implementation tasks permit parallel work only after approval and the test-first gate.

- [X] T006 [P] [US1] Add creation, lifecycle, initial-input, outcome, resume, and shared-context aggregate-limit invariant tests for `ResearchConversation` in `tests/Certus.Domain.Tests/Research/ResearchConversationTests.cs`.
- [X] T007 [P] [US1] Add artifact-content, evidence-provenance, related-question, approval-invariant, and 1–200-character logical storage-location validation tests in `tests/Certus.Domain.Tests/Research/QuestionObservationArtifactTests.cs`.
- [X] T008 [P] [US1] Add formulation response tests for exact raw input, eleven sections, quality-gate rejection, malformed-response retry behavior, independent proposals, a non-approvable `NeedsClarification` proposal, and updating that proposal to `ReadyForReview` only after a valid answer passes the quality gate, in `tests/Certus.Application.Tests/Research/QuestionFormulationAgentTests.cs`.
- [X] T009 [P] [US1] Add conversation-service tests for create, send, resume with pending proposals, no-go outcome, individual approval and rejection of approval while readiness is `NeedsClarification`, source-question preservation, only explicitly selected context in agent requests, cancellation propagation to agent/context ports, rejection at the 10-reference/10-MiB conversation limits without truncation, adapter-budget failure handling, and other operation failures in `tests/Certus.Application.Tests/Research/ResearchConversationServiceTests.cs`.
- [X] T010 [P] [US1] Add EF repository round-trip, ordering, relationship, and persistence-failure tests in `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchConversationRepositoryTests.cs`.
- [X] T011 [P] [US1] Add artifact approval, source-question immutability, transaction, and duplicate-approval tests in `tests/Certus.Infrastructure.Tests/Persistence/Research/QuestionObservationArtifactRepositoryTests.cs`.
- [X] T012 [P] [US1] Add local shared-content tests for accepted text/Markdown, per-file limits, generated storage keys, hashing, unsupported content, restart-readable references, and a configured root path occupied by a regular file failing visibly without fallback before content is accepted in `tests/Certus.Infrastructure.Tests/Research/ResearchSharedContextStorageTests.cs`.
- [X] T013 [P] [US1] Add URL-fetch tests for HTTP(S)-only input, supported media types, the 15-second timeout, 2 MiB response cap, five-redirect maximum, every A/AAAA answer being globally routable, connecting only through vetted resolutions, redirect revalidation, and fail-closed behavior on resolution changes in `tests/Certus.Infrastructure.Tests/Research/ResearchUrlFetcherTests.cs`.
- [X] T014 [P] [US1] Add component tests for conversation start, displayed Forex context, provider disclosure of messages, optional source-question content, and selected shared content, ordered messages, context sharing, displayed aggregate limits, logical-location validation errors, clarification blockers that disable approval, proposal review, resume, no-go outcome, and visible invalid-response/operation failures in `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs`.
- [X] T015 [P] [US1] Add fresh-scope and host-restart persistence tests for conversations, proposals including readiness/review status, context references, and approved artifacts in `tests/Certus.IntegrationTests/Research/ResearchConversationIntegrationTests.cs`.
- [X] T016 [P] [US1] Add `ResearchDomain_FeatureAggregates_Should_ExistInResearchContext` to assert by reflection that `ResearchConversation` and `QuestionObservationArtifact` exist in the Research assembly, plus `ResearchDomain_Should_NotDependOnOtherBoundedContexts` and `SharedKernel_Should_NotDependOnResearch` for AC-020 in `tests/Certus.ArchitectureTests/DependencyRuleTests.cs`; verify the expected initial failure for the missing aggregate types before implementation.

### Implementation for User Story 1

- [X] T017 [P] [US1] Implement ordered message and reviewable proposal entities, the typed formulation-content value object, and their enums in `src/Certus.Domain/Research/Entities/ResearchConversationMessage.cs`, `src/Certus.Domain/Research/Entities/ResearchConversationProposal.cs`, `src/Certus.Domain/Research/ValueObjects/QuestionObservationContent.cs`, `src/Certus.Domain/Research/Enums/ResearchConversationMessageRole.cs`, `src/Certus.Domain/Research/Enums/FormulationReadiness.cs`, `src/Certus.Domain/Research/Enums/ProposalReviewStatus.cs`, and `src/Certus.Domain/Research/Enums/EvidenceProvenance.cs`; use the canonical constraints in `data-model.md` for `ResearchConversationMessage.Id`, `ResearchConversationMessage.ConversationId`, `ResearchConversationMessage.Sequence`, `ResearchConversationMessage.Role`, `ResearchConversationMessage.Content`, `ResearchConversationMessage.CreatedAt`, `ResearchConversationMessage.Proposals`, `ResearchConversationProposal.ProposalId`, `ResearchConversationProposal.ConversationId`, `ResearchConversationProposal.MessageId`, `ResearchConversationProposal.Payload`, `ResearchConversationProposal.Readiness`, `ResearchConversationProposal.BlockingClarification`, `ResearchConversationProposal.ReviewStatus`, `ResearchConversationProposal.ApprovedArtifactId`, `QuestionObservationContent.RawInput`, `QuestionObservationContent.CoreObservationQuestion`, `QuestionObservationContent.Context`, `QuestionObservationContent.EvidenceItems`, `QuestionObservationContent.AssumptionsInterpretations`, `QuestionObservationContent.Unknowns`, `QuestionObservationContent.PrimaryResearchQuestion`, `QuestionObservationContent.RelatedQuestions`, `QuestionObservationContent.Scope`, `QuestionObservationContent.OpenClarifications`, `QuestionObservationEvidence.Claim`, `QuestionObservationEvidence.Provenance`, and `QuestionObservationEvidence.SourceReference`.
- [X] T018 [P] [US1] Implement `SharedContextReference` and its kind/extraction-status enums in `src/Certus.Domain/Research/Entities/SharedContextReference.cs`, `src/Certus.Domain/Research/Enums/SharedContextKind.cs`, and `src/Certus.Domain/Research/Enums/ContentExtractionStatus.cs`; use the canonical constraints in `data-model.md` for `SharedContextReference.Id`, `SharedContextReference.ConversationId`, `SharedContextReference.Kind`, `SharedContextReference.DisplayName`, `SharedContextReference.OriginalUrl`, `SharedContextReference.StorageKey`, `SharedContextReference.MediaType`, `SharedContextReference.SizeBytes`, `SharedContextReference.ContentHash`, `SharedContextReference.ExtractionStatus`, and `SharedContextReference.CreatedAt`.
- [X] T019 [US1] Implement the `ResearchConversation` aggregate and lifecycle enums in `src/Certus.Domain/Research/Aggregates/ResearchConversation.cs`, `src/Certus.Domain/Research/Enums/ResearchConversationStatus.cs`, and `src/Certus.Domain/Research/Enums/ResearchConversationOutcome.cs`; enforce at most 10 shared-context references and 10 MiB of combined source bytes, and use the canonical constraints in `data-model.md` for `ResearchConversation.Id`, `ResearchConversation.SourceQuestionId`, `ResearchConversation.Status`, `ResearchConversation.Outcome`, `ResearchConversation.OutcomeRationale`, `ResearchConversation.InitialRawInput`, `ResearchConversation.CreatedAt`, `ResearchConversation.UpdatedAt`, `ResearchConversation.Messages`, and `ResearchConversation.SharedContextReferences`.
- [X] T020 [US1] Implement evidence and related-question child entities in `src/Certus.Domain/Research/Entities/FormulationEvidence.cs` and `src/Certus.Domain/Research/Entities/RelatedResearchQuestion.cs`; use the canonical constraints in `data-model.md` for `FormulationEvidence.Id`, `FormulationEvidence.ArtifactId`, `FormulationEvidence.Claim`, `FormulationEvidence.Provenance`, `FormulationEvidence.SourceReference`, `RelatedResearchQuestion.Id`, `RelatedResearchQuestion.ArtifactId`, and `RelatedResearchQuestion.QuestionText`.
- [X] T021 [US1] Implement the approved `QuestionObservationArtifact` aggregate with scalar section fields and normalized evidence/related-question children in `src/Certus.Domain/Research/Aggregates/QuestionObservationArtifact.cs`; validate and trim `StorageLocation` as a 1–200-character logical label that is never used as a path, map a proposal's `QuestionObservationContent` at approval, and use the canonical constraints in `data-model.md` for `QuestionObservationArtifact.Id`, `QuestionObservationArtifact.ArtifactName`, `QuestionObservationArtifact.SourceConversationId`, `QuestionObservationArtifact.ProposalId`, `QuestionObservationArtifact.SourceQuestionId`, `QuestionObservationArtifact.StorageLocation`, `QuestionObservationArtifact.ApprovedAt`, `QuestionObservationArtifact.RawInput`, `QuestionObservationArtifact.CoreObservationQuestion`, `QuestionObservationArtifact.Context`, `QuestionObservationArtifact.EvidenceItems`, `QuestionObservationArtifact.AssumptionsInterpretations`, `QuestionObservationArtifact.Unknowns`, `QuestionObservationArtifact.PrimaryResearchQuestion`, `QuestionObservationArtifact.RelatedQuestions`, `QuestionObservationArtifact.Scope`, and `QuestionObservationArtifact.OpenClarifications`.
- [X] T022 [US1] Add repository contracts for conversation and artifact persistence in `src/Certus.Domain/Research/Repositories/IResearchConversationRepository.cs` and `src/Certus.Domain/Research/Repositories/IQuestionObservationArtifactRepository.cs`.
- [X] T023 [US1] Implement formulation-shape and quality-gate validation in `src/Certus.Application/Research/QuestionFormulationQualityGate.cs`, including verbatim `Raw Input`, all required sections, provenance distinctions, one primary question, and rejection of independently sourced or untraceable claims. Reject malformed responses, responses missing required section structure, and otherwise invalid responses without creating proposals or completing conversations; retain an otherwise valid, structurally complete proposal with unresolved facts that block safe formulation as non-approvable `NeedsClarification`, and allow it to become `ReadyForReview` only after a valid answer passes the full quality gate.
- [X] T024 [US1] Implement the Research conversation application service and its interface in `src/Certus.Application/Research/ResearchConversationService.cs` and `src/Certus.Application/Research/IResearchConversationService.cs` for create, message, shared-context, Forex context, resume, outcome, per-proposal approval/rejection, and cancellation propagation.
- [X] T025 [P] [US1] Add EF configurations for conversations, messages, proposals, and shared-context references in `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationConfiguration.cs`, `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationMessageConfiguration.cs`, `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationProposalConfiguration.cs`, and `src/Certus.Infrastructure/Persistence/Configurations/Research/SharedContextReferenceConfiguration.cs`.
- [X] T026 [P] [US1] Add EF configurations for Question / Observation artifacts, evidence, and related questions in `src/Certus.Infrastructure/Persistence/Configurations/Research/QuestionObservationArtifactConfiguration.cs`, `src/Certus.Infrastructure/Persistence/Configurations/Research/FormulationEvidenceConfiguration.cs`, and `src/Certus.Infrastructure/Persistence/Configurations/Research/RelatedResearchQuestionConfiguration.cs`, including the unique `(SourceConversationId, ProposalId)` constraint, restrictive source-question relationship, and 200-character maximum for `QuestionObservationArtifact.StorageLocation`.
- [X] T027 [US1] Add Research conversation, proposal, shared-context, and artifact DbSets to `src/Certus.Infrastructure/Persistence/CertusDbContext.cs`.
- [X] T028 [US1] Implement the Research conversation and artifact repositories in `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchConversationRepository.cs` and `src/Certus.Infrastructure/Persistence/Repositories/Research/QuestionObservationArtifactRepository.cs`, preserving atomic approval and explicit persistence failures.
- [X] T029 [US1] Implement local shared-file storage and text/Markdown validation in `src/Certus.Infrastructure/Research/LocalResearchContentStore.cs` and `src/Certus.Infrastructure/Research/ResearchSharedContextProcessor.cs`; enforce the documented formats and limits, report root initialization/write failures before accepting or submitting content without falling back, retain content until manual storage-root removal, use opaque generated storage keys, and persist hashes/metadata without deriving paths from filenames.
- [X] T030 [US1] Implement bounded HTTP(S) retrieval in `src/Certus.Infrastructure/Research/ResearchUrlFetcher.cs`; fetch only researcher-supplied URLs, enforce a 15-second total timeout and five-redirect maximum, reject any non-globally-routable A/AAAA answer, connect only to the vetted resolution, revalidate each redirect before connecting, fail closed on resolution changes, and reject unsupported media.
- [X] T031 [US1] Add an explicit unavailable-agent implementation in `src/Certus.Infrastructure/Research/UnavailableQuestionFormulationAgent.cs` so missing provider registration fails visibly instead of fabricating a response.
- [X] T032 [US1] Generate the EF migration for Research conversations, proposals, shared context, and Question / Observation artifacts under `src/Certus.Infrastructure/Migrations/`.
- [X] T033 [US1] Register Research repositories, services, shared-content adapters, and the explicit unavailable-agent default at `src/Certus.Infrastructure/DependencyInjection.cs` and `src/Certus.Dashboard/Program.cs`, using the validated configuration established by T004 and allowing a deployment-supplied agent implementation to replace the default.
- [X] T034 [P] [US1] Add the conversation list and standalone-create route in `src/Certus.Dashboard/Components/Pages/ResearchConversations.razor`, including displayed Forex context, status, empty, loading, and retrieval-failure states.
- [X] T035 [P] [US1] Add the conversation detail route in `src/Certus.Dashboard/Components/Pages/ResearchConversationDetail.razor`, including displayed Forex context, disclosure of messages/source question/selected content before provider submission, visible shared-context limits and failures, ordered messages, text/Markdown and URL sharing, clarification, proposal rendering, per-proposal approval/rejection with logical-location validation, resume, and visible invalid-response/operation failures.
- [X] T036 [P] [US1] Add navigation to conversations and a “start conversation” action from an existing question in `src/Certus.Dashboard/Components/Layout/NavMenu.razor` and `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor`, passing the source-question ID without mutating the question.
- [X] T037 [P] [US1] Configure `CustomWebApplicationFactory` with the deterministic agent fake and an isolated shared-content root in `tests/Certus.IntegrationTests/CustomWebApplicationFactory.cs`.

**Checkpoint**: The complete P1 conversation workflow is independently testable with a deterministic agent. A live provider-backed run remains dependent on the deployment-supplied adapter described in `research.md`.

---

## Phase 4: Polish & Cross-Cutting Concerns

**Purpose**: Verify documentation, security boundaries, architecture, and release test order across the completed story.

- [X] T038 Update `specs/003-agent-assisted-research-intake/quickstart.md` with the final routes, configuration keys, persistence table names, and any implementation-time refinements to the documented manual journey.
- [ ] T039 Run the documented CI test sequence from `AGENTS.md` in its required order with `--settings coverage.runsettings --collect:"XPlat Code Coverage"`; verify 100% line coverage for handwritten Domain, Application, and Infrastructure source (generated EF migration files are excluded) and 100% coverage of Architecture rules, and resolve failures in `tests/Certus.Domain.Tests/`, `tests/Certus.Application.Tests/`, `tests/Certus.Infrastructure.Tests/`, `tests/Certus.IntegrationTests/`, and `tests/Certus.ArchitectureTests/`.
- [X] T040 Verify the deployment-supplied adapter preserves untrusted-context/source-scope handling, cancellation, documented finite limits, and visible pre-submission rejection without truncation when a request/history budget is exceeded; then execute the SQL Server durability and manual conversation checks in `specs/003-agent-assisted-research-intake/quickstart.md`. The deployment adapter is unavailable, so the unavailable-agent path is verified and the provider-backed manual workflow remains an external prerequisite.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: T001 tests the default storage-root contract before its configuration is added.
- **Foundational (Phase 2)**: T001/T002 must be reviewed and approved before T003/T004/T005. T001 must show its expected red for the absent default and missing/blank validation; T002's expected initial red is the missing API contract. Complete T003/T004/T005 before user-story tests.
- **User Story 1 (Phase 3)**: All US1 tests and implementation depend on the foundational configuration and ports. Write the US1 tests first, then implement the domain, application, persistence, content handling, and UI layers in dependency order.
- **Polish (Phase 4)**: Depends on the P1 workflow implementation and its focused tests.

### User Story Dependencies

- **User Story 1 (P1)**: No dependency on another user story. It depends only on the existing ResearchQuestion capability and the Phase 1–2 setup.

### Within User Story 1

- Test files T006–T016 can be authored in parallel; use fakes and avoid live providers or URLs.
- T006–T016 must be written, reviewed, approved, and verified failing for their expected reasons before any implementation task T017–T037 starts. T016's expected initial failure is the absence of the new Research aggregate types.
- Domain types T017–T021 precede repository contracts and EF mappings that depend on them.
- Repository contracts and application ports precede application services.
- EF configurations precede DbContext/migration generation; repositories and adapters precede DI registration.
- Application service and DI registration precede the Dashboard routes.
- The final manual provider-backed check is conditional on the external adapter prerequisite; automated tests must still cover the unavailable-agent path.

### Dependency Graph

```text
T001 -> T003 -> T004; T002 -> T005
T004 + T005 -> T006–T016 (write, review, approve, and verify expected red for all US1 tests, including missing Research types in T016)
T006–T016 -> T017–T037 (implementation cannot begin until approval and the test-first gate pass)
T017 + T018 -> T019
T017 -> T020 -> T021; T021 also requires T017
T019 + T021 -> T022
T017 -> T023
T022 + T023 -> T024
T019 -> T025; T020 + T021 -> T026; T025 + T026 -> T027
T027 -> T028 and T032
T005 + T018 -> T029 and T030; T005 -> T031
T024 + T028 + T029 + T030 + T031 -> T033
T033 -> T034–T037 (separate UI and test-fixture files)
T034–T037 -> T038–T040
```

### Parallel Opportunities

- T001 and T002 test tasks can proceed independently. T003 and T005 implementations can proceed in parallel only after both tests are reviewed, approved, and their expected initial failures are recorded; T004 follows T003.
- T006–T016 target different test files and can be authored in parallel; obtain approval for the complete suite and verify each expected initial failure before implementation, including T016's missing-type failure.
- After approval and the behavioral test-first gate, T017 and T018 can proceed in parallel. T019 depends on the conversation message and shared-context types; T020 follows T017's evidence-provenance type; T021 depends on the content value object and T020's persisted evidence/related-question children.
- T025 and T026 configure distinct Research persistence aggregates.
- T029, T030, and T031 implement separate adapters behind the Phase 2 ports.
- T034–T036 and T037 touch separate Dashboard/test-fixture files after T033 and can proceed in parallel.

---

## Parallel Example: User Story 1

```text
# Write acceptance-focused tests in parallel before implementation:
T006 ResearchConversation domain tests
T007 QuestionObservationArtifact domain tests
T008 QuestionFormulationAgent application tests
T009 ResearchConversationService application tests
T010 ResearchConversationRepository infrastructure tests
T011 QuestionObservationArtifactRepository infrastructure tests
T012 shared-content storage tests
T013 URL-fetch security tests
T014 conversation component tests
T015 conversation persistence integration tests
T016 Research architecture-isolation tests

# After domain types exist, independent persistence configurations and adapters can proceed:
T025 conversation/context EF mappings
T026 artifact/evidence EF mappings
T029 local shared-content storage
T030 bounded URL retrieval
T031 unavailable-agent adapter
```

## Implementation Strategy

### MVP First

1. Complete Phase 1 and Phase 2.
2. Author the P1 acceptance tests and verify their expected initial failures.
3. Implement the standalone conversation and clarification loop with the deterministic agent boundary.
4. Add shared-context handling, outcomes, and individual artifact approval.
5. **STOP and VALIDATE** the independent test criteria for User Story 1, including persistence and the unavailable-provider path.
6. Run the deployment-backed manual journey only when the external agent adapter is available.

### Incremental Delivery

1. Deliver durable Research conversation and status handling.
2. Add the provider-neutral clarification/formulation boundary and quality gate.
3. Add explicitly shared text/Markdown files and safe user-provided URL retrieval.
4. Add individual proposal approval and source-question linking.
5. Finish with UI integration, restart durability, and the CI test sequence.

## Notes

- Every task has an unchecked checkbox, sequential ID, required story label where applicable, and at least one exact file path.
- `[P]` appears only where tasks operate on independent files and have no unmet dependency.
- Data-model constraints are cited in the implementing tasks by exact `Entity.field` names from `data-model.md`.
- The concrete AI provider adapter and credentials remain outside this feature; do not make automated tests depend on them.
