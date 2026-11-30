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

**Purpose**: Add feature configuration to the existing Dashboard without introducing a new project or service.

- [ ] T001 [P] Add the default research-content storage-root setting under `ResearchIntake` in `src/Certus.Dashboard/appsettings.json`.

---

## Phase 2: Foundational

**Purpose**: Establish configuration and integration boundaries required by the conversation workflow.

**Checkpoint**: Complete these boundaries before implementing the user story.

- [ ] T002 Bind `ResearchIntake` configuration to an options type and validate the storage-root setting in `src/Certus.Infrastructure/Research/ResearchIntakeOptions.cs` and `src/Certus.Infrastructure/DependencyInjection.cs`.
- [ ] T003 [P] Define provider-neutral agent and shared-context ports plus typed turn/result DTOs in `src/Certus.Application/Research/Ports/IQuestionFormulationAgent.cs`, `src/Certus.Application/Research/Ports/IResearchSharedContextProcessor.cs`, `src/Certus.Application/Research/DTOs/QuestionFormulationRequest.cs`, `src/Certus.Application/Research/DTOs/QuestionFormulationResult.cs`, `src/Certus.Application/Research/DTOs/QuestionFormulationDraft.cs`, and `src/Certus.Application/Research/DTOs/ResearchSharedContextDto.cs`.

---

## Phase 3: User Story 1 - Formulate Research Questions with an Agent (Priority: P1) 🎯 MVP

**Goal**: Let a solo researcher discuss an idea in a durable standalone or question-linked conversation, share explicitly selected text files or URLs, receive clarification or formulation proposals, and individually approve artifacts without overwriting the source question.

**Independent Test**: Start a standalone and a question-linked conversation, submit an idea and supported context, answer a clarification, and verify either complete reviewable formulation proposals or a retained not-worth-pursuing recommendation. Approve one proposal and reject another; verify only the approved proposal becomes an artifact, the source question remains unchanged, and conversation data survives reload/restart.

### Tests for User Story 1

> Write these tests first and verify they fail for the expected reasons. Use fakes for the agent and HTTP responses; do not call a live provider or external URL.

- [ ] T004 [P] [US1] Add creation, lifecycle, initial-input, outcome, and resume invariant tests for `ResearchConversation` in `tests/Certus.Domain.Tests/Research/ResearchConversationTests.cs`.
- [ ] T005 [P] [US1] Add artifact-content, evidence-provenance, related-question, and approval-invariant tests in `tests/Certus.Domain.Tests/Research/QuestionObservationArtifactTests.cs`.
- [ ] T006 [P] [US1] Add formulation response tests for exact raw input, eleven sections, quality-gate rejection, focused clarification, and independent proposals in `tests/Certus.Application.Tests/Research/QuestionFormulationAgentTests.cs`.
- [ ] T007 [P] [US1] Add conversation-service tests for create, send, resume, no-go outcome, individual approval, source-question preservation, and failure handling in `tests/Certus.Application.Tests/Research/ResearchConversationServiceTests.cs`.
- [ ] T008 [P] [US1] Add EF repository round-trip, ordering, relationship, and persistence-failure tests in `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchConversationRepositoryTests.cs`.
- [ ] T009 [P] [US1] Add artifact approval, source-question immutability, transaction, and duplicate-approval tests in `tests/Certus.Infrastructure.Tests/Persistence/Research/QuestionObservationArtifactRepositoryTests.cs`.
- [ ] T010 [P] [US1] Add local shared-content tests for accepted text/Markdown, limits, generated storage keys, hashing, unsupported content, and restart-readable references in `tests/Certus.Infrastructure.Tests/Research/ResearchSharedContextStorageTests.cs`.
- [ ] T011 [P] [US1] Add URL-fetch tests for HTTP(S)-only input, supported media types, the 15-second timeout, 2 MiB response cap, five-redirect maximum, redirect revalidation, and private/loopback/link-local address rejection in `tests/Certus.Infrastructure.Tests/Research/ResearchUrlFetcherTests.cs`.
- [ ] T012 [P] [US1] Add component tests for conversation start, provider disclosure, ordered messages, context sharing, proposal review, resume, no-go outcome, and visible failures in `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs`.
- [ ] T013 [P] [US1] Add fresh-scope and host-restart persistence tests for conversations, proposals, context references, and approved artifacts in `tests/Certus.IntegrationTests/Research/ResearchConversationIntegrationTests.cs`.
- [ ] T014 [P] [US1] Extend bounded-context isolation tests for Research and SharedKernel in `tests/Certus.ArchitectureTests/DependencyRuleTests.cs`.

### Implementation for User Story 1

- [ ] T015 [P] [US1] Implement ordered message and reviewable proposal entities, the typed formulation-content value object, and their enums in `src/Certus.Domain/Research/Entities/ResearchConversationMessage.cs`, `src/Certus.Domain/Research/Entities/ResearchConversationProposal.cs`, `src/Certus.Domain/Research/ValueObjects/QuestionObservationContent.cs`, `src/Certus.Domain/Research/Enums/ResearchConversationMessageRole.cs`, `src/Certus.Domain/Research/Enums/FormulationReadiness.cs`, `src/Certus.Domain/Research/Enums/ProposalReviewStatus.cs`, and `src/Certus.Domain/Research/Enums/EvidenceProvenance.cs`; use the canonical constraints in `data-model.md` for `ResearchConversationMessage.Id`, `ResearchConversationMessage.ConversationId`, `ResearchConversationMessage.Sequence`, `ResearchConversationMessage.Role`, `ResearchConversationMessage.Content`, `ResearchConversationMessage.CreatedAt`, `ResearchConversationMessage.Proposals`, `ResearchConversationProposal.ProposalId`, `ResearchConversationProposal.ConversationId`, `ResearchConversationProposal.MessageId`, `ResearchConversationProposal.Payload`, `ResearchConversationProposal.Readiness`, `ResearchConversationProposal.BlockingClarification`, `ResearchConversationProposal.ReviewStatus`, `ResearchConversationProposal.ApprovedArtifactId`, `QuestionObservationContent.RawInput`, `QuestionObservationContent.CoreObservationQuestion`, `QuestionObservationContent.Context`, `QuestionObservationContent.EvidenceItems`, `QuestionObservationContent.AssumptionsInterpretations`, `QuestionObservationContent.Unknowns`, `QuestionObservationContent.PrimaryResearchQuestion`, `QuestionObservationContent.RelatedQuestions`, `QuestionObservationContent.Scope`, `QuestionObservationContent.OpenClarifications`, `QuestionObservationEvidence.Claim`, `QuestionObservationEvidence.Provenance`, and `QuestionObservationEvidence.SourceReference`.
- [ ] T016 [P] [US1] Implement `SharedContextReference` and its kind/extraction-status enums in `src/Certus.Domain/Research/Entities/SharedContextReference.cs`, `src/Certus.Domain/Research/Enums/SharedContextKind.cs`, and `src/Certus.Domain/Research/Enums/ContentExtractionStatus.cs`; use the canonical constraints in `data-model.md` for `SharedContextReference.Id`, `SharedContextReference.ConversationId`, `SharedContextReference.Kind`, `SharedContextReference.DisplayName`, `SharedContextReference.OriginalUrl`, `SharedContextReference.StorageKey`, `SharedContextReference.MediaType`, `SharedContextReference.SizeBytes`, `SharedContextReference.ContentHash`, `SharedContextReference.ExtractionStatus`, and `SharedContextReference.CreatedAt`.
- [ ] T017 [US1] Implement the `ResearchConversation` aggregate and lifecycle enums in `src/Certus.Domain/Research/Aggregates/ResearchConversation.cs`, `src/Certus.Domain/Research/Enums/ResearchConversationStatus.cs`, and `src/Certus.Domain/Research/Enums/ResearchConversationOutcome.cs`; use the canonical constraints in `data-model.md` for `ResearchConversation.Id`, `ResearchConversation.SourceQuestionId`, `ResearchConversation.Status`, `ResearchConversation.Outcome`, `ResearchConversation.OutcomeRationale`, `ResearchConversation.InitialRawInput`, `ResearchConversation.CreatedAt`, `ResearchConversation.UpdatedAt`, `ResearchConversation.Messages`, and `ResearchConversation.SharedContextReferences`.
- [ ] T018 [US1] Implement evidence and related-question child entities in `src/Certus.Domain/Research/Entities/FormulationEvidence.cs` and `src/Certus.Domain/Research/Entities/RelatedResearchQuestion.cs`; use the canonical constraints in `data-model.md` for `FormulationEvidence.Id`, `FormulationEvidence.ArtifactId`, `FormulationEvidence.Claim`, `FormulationEvidence.Provenance`, `FormulationEvidence.SourceReference`, `RelatedResearchQuestion.Id`, `RelatedResearchQuestion.ArtifactId`, and `RelatedResearchQuestion.QuestionText`.
- [ ] T019 [US1] Implement the approved `QuestionObservationArtifact` aggregate with `QuestionObservationContent` in `src/Certus.Domain/Research/Aggregates/QuestionObservationArtifact.cs`; use the canonical constraints in `data-model.md` for `QuestionObservationArtifact.Id`, `QuestionObservationArtifact.ArtifactName`, `QuestionObservationArtifact.SourceConversationId`, `QuestionObservationArtifact.ProposalId`, `QuestionObservationArtifact.SourceQuestionId`, `QuestionObservationArtifact.StorageLocation`, `QuestionObservationArtifact.ApprovedAt`, and `QuestionObservationArtifact.Content`.
- [ ] T020 [US1] Add repository contracts for conversation and artifact persistence in `src/Certus.Domain/Research/Repositories/IResearchConversationRepository.cs` and `src/Certus.Domain/Research/Repositories/IQuestionObservationArtifactRepository.cs`.
- [ ] T021 [US1] Implement formulation-shape and quality-gate validation in `src/Certus.Application/Research/QuestionFormulationQualityGate.cs`, including verbatim `Raw Input`, all required sections, provenance distinctions, one primary question, and rejection of out-of-scope claims.
- [ ] T022 [US1] Implement the Research conversation application service and its interface in `src/Certus.Application/Research/ResearchConversationService.cs` and `src/Certus.Application/Research/IResearchConversationService.cs` for create, message, shared-context, resume, outcome, and per-proposal approval/rejection operations.
- [ ] T023 [P] [US1] Add EF configurations for conversations, messages, proposals, and shared-context references in `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationConfiguration.cs`, `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationMessageConfiguration.cs`, `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationProposalConfiguration.cs`, and `src/Certus.Infrastructure/Persistence/Configurations/Research/SharedContextReferenceConfiguration.cs`.
- [ ] T024 [P] [US1] Add EF configurations for Question / Observation artifacts, evidence, and related questions in `src/Certus.Infrastructure/Persistence/Configurations/Research/QuestionObservationArtifactConfiguration.cs`, `src/Certus.Infrastructure/Persistence/Configurations/Research/FormulationEvidenceConfiguration.cs`, and `src/Certus.Infrastructure/Persistence/Configurations/Research/RelatedResearchQuestionConfiguration.cs`, including the unique `(SourceConversationId, ProposalId)` constraint and restrictive source-question relationship.
- [ ] T025 [US1] Add Research conversation, proposal, shared-context, and artifact DbSets to `src/Certus.Infrastructure/Persistence/CertusDbContext.cs`.
- [ ] T026 [US1] Implement the Research conversation and artifact repositories in `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchConversationRepository.cs` and `src/Certus.Infrastructure/Persistence/Repositories/Research/QuestionObservationArtifactRepository.cs`, preserving atomic approval and explicit persistence failures.
- [ ] T027 [US1] Implement local shared-file storage and text/Markdown validation in `src/Certus.Infrastructure/Research/LocalResearchContentStore.cs` and `src/Certus.Infrastructure/Research/ResearchSharedContextProcessor.cs`; enforce the documented formats and limits, retain content until manual storage-root removal, use opaque generated storage keys, and persist hashes/metadata without deriving paths from filenames.
- [ ] T028 [US1] Implement bounded HTTP(S) retrieval in `src/Certus.Infrastructure/Research/ResearchUrlFetcher.cs`; fetch only researcher-supplied URLs, enforce a 15-second total timeout and five-redirect maximum, revalidate redirects and resolved addresses, and reject private/local destinations and unsupported media.
- [ ] T029 [US1] Add an explicit unavailable-agent implementation in `src/Certus.Infrastructure/Research/UnavailableQuestionFormulationAgent.cs` so missing provider registration fails visibly instead of fabricating a response.
- [ ] T030 [US1] Generate the EF migration for Research conversations, proposals, shared context, and Question / Observation artifacts under `src/Certus.Infrastructure/Migrations/`.
- [ ] T031 [US1] Register Research repositories, services, shared-content adapters, options, and the explicit unavailable-agent default at `src/Certus.Infrastructure/DependencyInjection.cs` and `src/Certus.Dashboard/Program.cs`, allowing a deployment-supplied agent implementation to replace the default.
- [ ] T032 [P] [US1] Add the conversation list and standalone-create route in `src/Certus.Dashboard/Components/Pages/ResearchConversations.razor`, including status, empty, loading, and retrieval-failure states.
- [ ] T033 [P] [US1] Add the conversation detail route in `src/Certus.Dashboard/Components/Pages/ResearchConversationDetail.razor`, including disclosure before provider submission, ordered messages, text/Markdown and URL sharing, clarification, proposal rendering, per-proposal approval/rejection, resume, and visible operation failures.
- [ ] T034 [P] [US1] Add navigation to conversations and a “start conversation” action from an existing question in `src/Certus.Dashboard/Components/Layout/NavMenu.razor` and `src/Certus.Dashboard/Components/Pages/ResearchQuestionDetail.razor`, passing the source-question ID without mutating the question.
- [ ] T035 [P] [US1] Configure `CustomWebApplicationFactory` with the deterministic agent fake and an isolated shared-content root in `tests/Certus.IntegrationTests/CustomWebApplicationFactory.cs`.

**Checkpoint**: The complete P1 conversation workflow is independently testable with a deterministic agent. A live provider-backed run remains dependent on the deployment-supplied adapter described in `research.md`.

---

## Phase 4: Polish & Cross-Cutting Concerns

**Purpose**: Verify documentation, security boundaries, architecture, and release test order across the completed story.

- [ ] T036 Update `specs/003-agent-assisted-research-intake/quickstart.md` with the final routes, configuration keys, persistence table names, and any implementation-time refinements to the documented manual journey.
- [ ] T037 Run the documented CI test sequence from `AGENTS.md` and resolve failures in the affected `tests/Certus.Domain.Tests/`, `tests/Certus.Application.Tests/`, `tests/Certus.Infrastructure.Tests/`, `tests/Certus.IntegrationTests/`, and `tests/Certus.ArchitectureTests/` projects.
- [ ] T038 Execute the SQL Server durability and manual conversation checks in `specs/003-agent-assisted-research-intake/quickstart.md` when a deployment-supplied agent adapter is available; otherwise verify the explicit unavailable-agent path and record the external prerequisite.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: T001 establishes the feature storage-root default.
- **Foundational (Phase 2)**: T002 consumes the T001 storage configuration; T003 establishes the provider-neutral application boundaries. Both must finish before the user-story work.
- **User Story 1 (Phase 3)**: All US1 tests and implementation depend on the foundational configuration and ports. Write the US1 tests first, then implement the domain, application, persistence, content handling, and UI layers in dependency order.
- **Polish (Phase 4)**: Depends on the P1 workflow implementation and its focused tests.

### User Story Dependencies

- **User Story 1 (P1)**: No dependency on another user story. It depends only on the existing ResearchQuestion capability and the Phase 1–2 setup.

### Within User Story 1

- Test files T004–T014 can be authored in parallel; use fakes and avoid live providers or URLs.
- Domain types T015–T019 precede repository contracts and EF mappings that depend on them.
- Repository contracts and application ports precede application services.
- EF configurations precede DbContext/migration generation; repositories and adapters precede DI registration.
- Application service and DI registration precede the Dashboard routes.
- The final manual provider-backed check is conditional on the external adapter prerequisite; automated tests must still cover the unavailable-agent path.

### Dependency Graph

```text
T001 -> T002; T003 is independent
T002 + T003 -> T004–T014 (write US1 tests first; test files are parallel)
T015 + T016 -> T017
T015 -> T018 -> T019; T019 also requires T015
T017 + T019 -> T020
T015 -> T021
T020 + T021 -> T022
T017 -> T023; T018 + T019 -> T024; T023 + T024 -> T025
T025 -> T026 and T030
T003 + T016 -> T027 and T028; T003 -> T029
T022 + T026 + T027 + T028 + T029 -> T031
T031 -> T032–T035 (separate UI and test-fixture files)
T032–T035 -> T036–T038
```

### Parallel Opportunities

- T002 and T003 can proceed independently after T001.
- T004–T014 target different test files and can be authored in parallel.
- T015 and T016 can proceed in parallel. T017 depends on the conversation message and shared-context types; T018 follows T015's evidence-provenance type; T019 depends on the content value object and T018's persisted evidence/related-question children.
- T023 and T024 configure distinct Research persistence aggregates.
- T027, T028, and T029 implement separate adapters behind the Phase 2 ports.
- T032–T034 and T035 touch separate Dashboard/test-fixture files after T031 and can proceed in parallel.

---

## Parallel Example: User Story 1

```text
# Write acceptance-focused tests in parallel before implementation:
T004 ResearchConversation domain tests
T005 QuestionObservationArtifact domain tests
T006 QuestionFormulationAgent application tests
T007 ResearchConversationService application tests
T008 ResearchConversationRepository infrastructure tests
T009 QuestionObservationArtifactRepository infrastructure tests
T010 shared-content storage tests
T011 URL-fetch security tests
T012 conversation component tests
T013 conversation persistence integration tests
T014 Research architecture-isolation tests

# After domain types exist, independent persistence configurations and adapters can proceed:
T023 conversation/context EF mappings
T024 artifact/evidence EF mappings
T027 local shared-content storage
T028 bounded URL retrieval
T029 unavailable-agent adapter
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
