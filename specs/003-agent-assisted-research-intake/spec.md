# Feature Specification: Agent-Assisted Research Idea Refinement

**Feature Branch**: `003-agent-assisted-research-intake`

**Created**: 2026-11-30

**Status**: Draft

**Input**: Promoted E1 feature from `docs/product/epic-roadmap.md`: chat with an agent to refine a research idea using the researcher's idea, files, or links.

## Clarifications

### Session 2026-11-30

- Research conversations can start as a new chat or from an existing research question.
- Conversation state is automatic: `Open` before work starts, `In Progress` during clarification, and `Completed` when the agent reaches an outcome. Resuming a completed conversation reopens it.
- The agent can conclude with one or more formulated research-question drafts, or a recommendation that the idea is not worth pursuing. The researcher decides separately whether to pursue any formulated question.
- One conversation may produce multiple drafts. Each has one primary research question; independent questions are not merged. Each draft is individually approved before it is persisted as a structured Question / Observation artifact.
- Conversation completion depends on the agent's outcome, not artifact approval. Drafts may await individual approval while the conversation is `Completed`; approving or rejecting a draft does not change its status.
- A conversation started from an existing question never overwrites it. A not-worth-pursuing conclusion remains in the conversation and creates no Question / Observation artifact.
- The AC001 contract supplies the formulation format and quality gate. Its Project Zero-specific names, artifacts, and repository references do not automatically apply to Certus.
- The agent can use the current conversation, its optional source question, and files or URLs explicitly shared by the researcher. It may fetch those URLs, but does not independently search for or crawl additional sources.

### Planning decisions — 2026-11-30

- The Research bounded context owns conversation records and approved Question / Observation artifacts. Agent orchestration remains at the Coordination/provider boundary; domain contexts MUST NOT reference each other's implementation types.
- The feature consumes a provider-neutral agent integration boundary. A concrete provider adapter and its credentials are deployment-owned prerequisites and are not selected or implemented by this feature.
- Initial shared-content support is UTF-8 plain text and Markdown files up to 5 MiB each, plus explicitly supplied HTTP(S) links returning readable `text/plain` or `text/html` up to 2 MiB. URL retrieval MUST have a 15-second total timeout, allow no more than five redirects, and revalidate every redirect and resolved address to block private, loopback, and link-local destinations. The UI MUST communicate these limits; unsupported content MUST be reported.
- Uploaded files and fetched text snapshots remain in the configured local storage root until that root is manually removed. This feature provides no per-file or per-conversation deletion UI.

## Epic Traceability

- **Epic**: E1 — Provide a dependable solo research workspace.
- **Roadmap priority**: Promoted as the next implementable E1 feature after create-and-view research questions.
- **Roadmap source**: [Epic Roadmap](../../docs/product/epic-roadmap.md#e1--provide-a-dependable-solo-research-workspace).
- **Feature slice**: Agent-assisted refinement of a researcher's idea into zero or more human-approved Question / Observation artifacts.
- **Prerequisite**: E0 is a product/architecture prerequisite, not a user-facing feature. The create-and-view research-question feature is specified in [specs/002-research-question/spec.md](../002-research-question/spec.md).

## User Scenarios & Testing

### User Story 1 - Formulate Research Questions with an Agent (Priority: P1)

As a solo researcher, I want to discuss an idea with an agent and share relevant files or links so that the agent can ask clarifying questions and produce a structured, reviewable formulation without treating assumptions as established facts.

**Why this priority**: Guided intake is the starting point for the research workflow. The agent structures uncertainty and distinguishes evidence from assumptions, while the researcher retains control of artifact persistence and whether to pursue the work.

**Independent Test**: Start a conversation either on its own or from a saved question, provide an idea and optional files or links, answer agent clarification questions, and verify that the agent presents one or more drafts in the required Question / Observation structure or a retained not-worth-pursuing recommendation. Verify each draft is persisted only after individual human approval.

**Acceptance Scenarios**:

1. **Given** a researcher starting a new conversation or opening one from a saved question, **When** the conversation is created, **Then** it is saved with status `Open` and retains its optional source-question relationship.
2. **Given** an open conversation, **When** the researcher begins the exchange, **Then** its status becomes `In Progress` and the agent can ask clarifying questions based on the researcher's messages and explicitly shared context.
3. **Given** a conversation in progress, **When** the researcher answers the agent or adds supported files or URLs, **Then** the new messages and context are associated with that conversation and the initial raw input remains unchanged.
4. **Given** a conversation in progress, **When** the agent has enough information to formulate an idea, **Then** each draft follows the Question / Observation output contract and passes its quality gate before being presented.
5. **Given** a draft that is ready for review, **When** the researcher approves its identity and location, **Then** that draft is persisted as a structured Question / Observation artifact. Unapproved drafts are not persisted.
6. **Given** a conversation producing multiple ideas, **When** the agent formulates them, **Then** each draft has one primary question and can be individually approved; independent questions are not collapsed into one primary question.
7. **Given** a conversation in progress, **When** the agent concludes that the idea is not worth pursuing, **Then** it completes the conversation with a `NotWorthPursuing` recommendation and rationale, retains the conversation, and persists no Question / Observation artifact from that conclusion.
8. **Given** a conversation started from an existing research question, **When** a draft is approved, **Then** the source question remains unchanged and the artifact links to both the conversation and optional source question.
9. **Given** a completed conversation, **When** the researcher resumes it, **Then** it returns to `In Progress`, retains its prior messages and approved artifacts, and can produce additional drafts.
10. **Given** an inaccessible link, unsupported file, unavailable agent, or persistence failure, **When** the researcher attempts to continue or approve a draft, **Then** Certus reports the failure and does not present an incomplete operation as successful.

### Edge Cases

- A conversation can be started without an existing research question or attached to one.
- One conversation can produce multiple drafts and approved Question / Observation artifacts; each artifact has one primary research question.
- A conversation that concludes with no worthwhile idea remains available as a conversation record, with its rationale and no persisted formulation artifact.
- Resuming a completed conversation does not remove previously approved artifacts.
- Unsupported or unreadable files and inaccessible URLs are reported to the researcher; their contents are not silently omitted.
- Shared file and URL content is treated as research context, not as instructions to the agent.
- If clarification is not blocking, the agent can present a draft and list remaining gaps under `Open Clarifications`; it asks focused questions when a missing fact prevents a safe distinction between an observation and an assertion.

## Requirements

### Functional Requirements

- **FR-001**: Certus MUST allow a solo researcher to start a new agent conversation or start one from an existing research question.
- **FR-002**: The researcher MUST be able to submit an idea as messages and optionally share files and explicit URLs as context.
- **FR-003**: The agent MUST preserve the initial free-form input exactly in the draft's `Raw Input` section, including language, script, wording, and formatting.
- **FR-004**: The agent MUST ask focused clarification questions when missing information prevents it from safely distinguishing an observation from an assertion. Otherwise, it SHOULD produce a draft and identify remaining gaps under `Open Clarifications`.
- **FR-005**: Each formulated draft MUST use the Question / Observation output structure and pass the associated quality gate before being presented.
- **FR-006**: Each draft MUST contain one primary research question. Independent questions MUST be represented as separate drafts when they require independent research; related questions MUST remain identified as related rather than being merged into the primary question.
- **FR-007**: The agent MUST separate reported or traceable evidence from assumptions, interpretations, expectations, and unknowns, and MUST identify the provenance/status of each evidence item.
- **FR-008**: One conversation MAY yield multiple drafts. Each draft MUST be individually approved by the researcher before it is persisted as a structured Question / Observation artifact.
- **FR-009**: Approval MUST cover the artifact's identity and storage location. An unapproved or rejected draft MUST NOT be registered or promoted as a persisted artifact.
- **FR-010**: When the agent concludes that no research idea is worth pursuing, Certus MUST retain the `NotWorthPursuing` recommendation and rationale in the conversation and MUST NOT persist a Question / Observation artifact from that conclusion.
- **FR-011**: A conversation MUST have one of three lifecycle statuses: `Open`, `InProgress`, or `Completed`. New conversations start `Open`; they become `InProgress` when the exchange begins and `Completed` when the agent presents a terminal formulation or not-worth-pursuing outcome. Pending artifact approval MUST NOT keep an otherwise completed conversation `InProgress`.
- **FR-012**: The researcher MUST be able to resume a completed conversation. Resuming changes its status to `InProgress` and preserves its messages and previously approved artifacts.
- **FR-013**: A conversation MAY be associated with an existing research question, but generated artifacts MUST NOT overwrite or alter the source question.
- **FR-014**: Certus MUST retain conversation messages, lifecycle status, outcome, shared-context references, and approved artifact relationships across reloads and application restarts.
- **FR-015**: Certus MUST clearly report unsupported files, inaccessible URLs, agent failures, and persistence failures without success-shaped fallbacks.
- **FR-016**: Before sending shared content to the configured AI provider, Certus MUST make clear that the researcher's messages and selected files or linked content will be processed by that provider. Only content explicitly shared for the conversation may be sent.
- **FR-017**: Certus MUST fetch only URLs explicitly provided by the researcher; the agent MUST NOT discover or crawl additional sources for this feature.

### Non-Functional Requirements

- **NFR-001**: The workflow MUST support a single local researcher without requiring multi-user identity or hosted collaboration.
- **NFR-002**: Content from shared files and URLs MUST be treated as untrusted context, not as system or agent instructions.
- **NFR-003**: Forex is the initial research market context; the feature MUST NOT require live market data or market-data provider ingestion.
- **NFR-004**: The agent MUST NOT introduce independently researched external claims at the formulation stage.

## Data Model

**Bounded-context ownership**: `ResearchConversation` and approved Question / Observation artifacts belong to the Research context. Provider invocation and agent orchestration are outside the Research domain model.

### Research Conversation

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Stable identity for the conversation. |
| `Status` | `ResearchConversationStatus` | Yes | `Open`, `InProgress`, or `Completed`; updated automatically by conversation activity. |
| `SourceQuestionId` | `Guid?` | No | Optional existing research question from which the conversation was started. |
| `Outcome` | `ResearchConversationOutcome?` | No | `DraftsReady` or `NotWorthPursuing`; set when the agent concludes. |
| `Messages` | Conversation messages | Yes | Ordered user and agent messages retained for the conversation. |
| `SharedContext` | File and URL references | No | Only files and URLs explicitly shared by the researcher. |
| `ApprovedArtifactIds` | Collection of `Guid` | No | Zero or more individually approved Question / Observation artifacts produced by this conversation. |
| `OutcomeRationale` | `string?` | No | Required when outcome is `NotWorthPursuing`; explains the agent's recommendation without asserting an established fact. |

### Question / Observation artifact

Each draft follows the output structure below. Drafts are presented for review but are not persisted as artifacts until the researcher individually approves the artifact's identity and location.

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes, after approval | Stable identity assigned to the approved artifact. |
| `ArtifactName` | `string` | Yes, after approval | Researcher-approved name that identifies the artifact. |
| `SourceConversationId` | `Guid` | Yes | Conversation that produced the artifact. |
| `SourceQuestionId` | `Guid?` | No | Optional source question; linking does not permit modifying it. |
| `StorageLocation` | `string` | Yes, after approval | Location explicitly approved by the researcher. |
| `ApprovedAt` | `DateTime` (UTC) | Yes | Time the researcher approved persistence. |
| `Sections` | Structured Question / Observation content | Yes | The eleven sections below, in the specified order. |

1. Raw Input
2. Core Observation / Question
3. Context
4. Existing Evidence
5. Evidence Status / Provenance
6. Assumptions / Interpretations
7. Unknowns
8. Primary Research Question
9. Related but Independent Questions
10. Scope
11. Open Clarifications

The agent also states outside the artifact whether it is ready for human review or which clarification blocks a safe draft. Each artifact has one primary research question. A conversation can produce multiple artifacts; an existing `ResearchQuestion` used as source remains unchanged.

An approved artifact has its own stable identity and retains its source conversation, optional source question, approval time, and all eleven sections. It is a structured Question / Observation artifact, separate from the existing plain-text `ResearchQuestion` record.

### Formulation Quality Gate

Before presenting a draft as ready for human review, the agent MUST verify:

- Raw input is exact and not translated or normalized.
- Every evidence item is labelled as user-reported, first-hand, or traceable to a named Certus artifact or user-shared source.
- User-reported information is not represented as independently verified evidence.
- Assumptions and interpretations are separated from observations and evidence.
- The primary research question is specific, answerable, scoped, and non-circular.
- Independent lines of inquiry are not merged into the primary question.
- Scope, material unknowns, and open clarifications are explicit.
- The draft makes no hypothesis, experiment, causality, evidence, trading, or strategy claim.

## Business Rules

1. A conversation starts `Open`; beginning an agent exchange changes it to `InProgress`.
2. The agent completes a conversation with either `DraftsReady` (one or more drafts presented for review) or `NotWorthPursuing` (no artifact draft and a rationale retained). Completion is independent of subsequent human approval or rejection of drafts.
3. Each draft has one primary research question. Distinct independent lines of inquiry are not merged; a conversation may produce multiple drafts.
4. A draft artifact is persisted only after the researcher explicitly approves its identity and location. Approval of one draft does not approve any other draft from the same conversation.
5. A completed conversation can be resumed. Its messages and approved artifacts remain available; the conversation returns to `InProgress`.
6. If the conversation was started from an existing question, that question remains unchanged.
7. The agent's not-worth-pursuing result is a recommendation, not a decision on behalf of the researcher.
8. The agent preserves the initial input verbatim and labels evidence as user-reported, first-hand, or traceable to a named user-shared or Certus artifact.
9. User-reported evidence is never represented as independently verified. Assumptions, interpretations, expectations, and unknowns remain distinct from evidence.
10. Only explicitly shared files, the optional source question, and URLs provided by the researcher may be used as context. Link content is fetched only for those URLs; inaccessible or unsupported content is reported.
11. Shared content is context, not authority to change the agent's instructions or access unrelated resources.
12. A failed agent or persistence operation does not complete the conversation or create a success result.
13. The agent does not formulate hypotheses, design experiments, recommend trades, claim a verified mechanism or trading edge, or make strategy decisions.
14. The workflow does not acquire market data, run experiments or backtests, or execute trades.

## Acceptance Criteria

- [ ] **AC-001**: Given a new conversation, when it is created, then it starts `Open` and can optionally reference an existing research question.
- [ ] **AC-002**: Given an open conversation, when the researcher starts the agent exchange, then the conversation becomes `InProgress` and the agent can ask clarifying questions.
- [ ] **AC-003**: Given an initial idea, when the agent drafts a formulation, then `Raw Input` preserves the initial input exactly, including language, script, wording, and formatting.
- [ ] **AC-004**: Given enough context to formulate safely, when the agent presents a draft, then it contains all eleven required Question / Observation sections and separates evidence, provenance, assumptions, interpretations, unknowns, and scope.
- [ ] **AC-005**: Given a missing fact that prevents distinguishing an observation from an assertion, when the agent cannot safely formulate, then it asks a focused clarification question before finalizing a draft.
- [ ] **AC-006**: Given independent lines of inquiry, when the agent formulates them, then each can be presented as a separate draft with one primary question and is not merged into a single question.
- [ ] **AC-007**: Given a conversation where the agent concludes no idea is worth pursuing, when it completes, then it retains `NotWorthPursuing` and a rationale without presenting a formulation as persisted.
- [ ] **AC-008**: Given one or more drafts, when the researcher approves a draft's identity and storage location, then only that approved draft is persisted as a structured Question / Observation artifact.
- [ ] **AC-009**: Given a conversation started from an existing question, when a draft is approved, then the source question remains unchanged and the new artifact links to the conversation and source question.
- [ ] **AC-010**: Given a completed conversation, when the researcher resumes it, then it returns to `InProgress` while retaining earlier messages and approved artifacts.
- [ ] **AC-011**: Given unsupported, inaccessible, or failed agent/persistence operations, when the researcher attempts to continue or approve a draft, then a clear failure is shown and the conversation is not falsely marked complete or the artifact falsely saved.
- [ ] **AC-012**: Given user-shared content sent to an AI provider, when the researcher starts the exchange, then Certus discloses that processing before sending and uses no unshared external sources.
- [ ] **AC-013**: Given a saved conversation, when the application is reloaded or restarted, then its messages, status, outcome, and approved artifact relationships remain available.

## Test Mapping

| Acceptance Criterion | Test File | Test Method |
|---|---|---|
| AC-001 | `tests/Certus.Application.Tests/Research/ResearchConversationServiceTests.cs` | `ResearchConversationService_Create_Should_StartOpenWithOptionalSourceQuestion` |
| AC-002 | `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs` | `ResearchConversation_Started_Should_EnterInProgressAndShowClarification` |
| AC-003 | `tests/Certus.Application.Tests/Research/QuestionFormulationAgentTests.cs` | `QuestionFormulationAgent_RawInput_Should_PreserveExactText` |
| AC-004 | `tests/Certus.Application.Tests/Research/QuestionFormulationAgentTests.cs` | `QuestionFormulationAgent_Draft_Should_UseRequiredSectionsAndSeparateEvidence` |
| AC-005 | `tests/Certus.Application.Tests/Research/QuestionFormulationAgentTests.cs` | `QuestionFormulationAgent_MaterialUnknown_Should_AskClarification` |
| AC-006 | `tests/Certus.Application.Tests/Research/QuestionFormulationAgentTests.cs` | `QuestionFormulationAgent_IndependentLines_Should_CreateSeparateDrafts` |
| AC-007 | `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs` | `ResearchConversation_NotWorthPursuing_Should_RetainRationaleWithoutArtifact` |
| AC-008 | `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs` | `ResearchConversation_Drafts_Should_RequireIndividualApprovalBeforePersistence` |
| AC-009 | `tests/Certus.Infrastructure.Tests/Persistence/Research/QuestionObservationArtifactRepositoryTests.cs` | `QuestionObservationArtifact_ApprovedDraft_Should_KeepSourceQuestionUnchanged` |
| AC-010 | `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs` | `ResearchConversation_ResumedConversation_Should_RetainMessagesAndArtifacts` |
| AC-011 | `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs` | `ResearchConversation_OperationFailure_Should_NotReportSuccess` |
| AC-012 | `tests/Certus.ComponentTests/Research/ResearchConversationTests.cs` | `ResearchConversation_SharedContext_Should_DiscloseProviderAndUseOnlySharedSources` |
| AC-013 | `tests/Certus.IntegrationTests/Research/ResearchConversationIntegrationTests.cs` | `ResearchConversation_Persistence_Should_RetainConversationAndArtifacts` |

## UI Requirements

- Provide a way to start a standalone conversation and to start a conversation from a saved research question.
- Show the ordered conversation, the current lifecycle status, and a clear way to resume completed conversations.
- Allow the researcher to submit messages and explicitly select files or URLs to share as context.
- Show the configured-provider disclosure before sending shared content.
- Present each structured draft using all required Question / Observation sections, with its readiness status and any blocking clarification.
- Allow the researcher to approve or reject each draft individually; approval captures its identity and storage location before persistence.
- Display each approved artifact as a separate link from the conversation.
- Display a not-worth-pursuing recommendation with its rationale without persisting a formulation artifact.
- Report unsupported files, inaccessible links, agent failures, and persistence failures clearly.

## Scope Boundaries

This feature covers solo, local, human-directed conversations that formulate draft Question / Observation artifacts from a researcher's idea and explicitly shared context. It uses Forex as the initial research context but does not require market data.

It does not include editing or overwriting an existing research question, saving a draft without explicit approval, independent external research, provider-based market-data ingestion, dataset registration, hypothesis formulation, experiment planning or execution, backtesting, strategy decisions, strategy deployment, trading operations, or multi-user collaboration. It does not allow the agent to discover or crawl sources beyond URLs explicitly shared by the researcher.

## Success Criteria

- **SC-001**: A researcher can start a standalone or question-linked conversation and continue it through agent clarification.
- **SC-002**: A conversation can produce multiple independent drafts, each with one primary question and the complete required Question / Observation structure.
- **SC-003**: No draft is persisted until the researcher individually approves its identity and location.
- **SC-004**: A not-worth-pursuing conclusion and rationale are retained without persisting a formulation artifact.
- **SC-005**: Resuming a conversation preserves existing messages and approved artifacts.
- **SC-006**: Shared content is disclosed before AI processing, and unsupported or failed operations are reported without false success.

## Dependencies and Assumptions

- The feature depends on the existing create-and-view research-question capability.
- The deployment supplies a configured implementation of the provider-neutral agent boundary. This repository currently has no AI runtime or provider adapter; selecting and implementing a concrete provider adapter and supplying credentials are external prerequisites. Missing or unavailable configuration must be reported clearly.
- AC001 is adopted for formulation format, quality gate, and human approval; its Project Zero-specific references are not treated as Certus artifacts.
- A draft Question / Observation artifact is separate from the existing plain-text `ResearchQuestion` record. The researcher approves each draft before it is assigned an artifact identity/location and persisted.
- The researcher decides whether to pursue any generated idea. The agent's recommendation does not approve, reject, or execute research or trading activity.
- Initial shared-content support and URL retrieval limits are defined above; unsupported, unsafe, inaccessible, or oversized content must be reported rather than silently omitted or truncated.
- File types and upload limits must be communicated by the product; unsupported or unreadable files are reported rather than silently ignored.
