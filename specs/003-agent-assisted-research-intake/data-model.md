# Data Model: Agent-Assisted Research Idea Refinement

**Feature**: [spec.md](./spec.md)
**Plan**: [plan.md](./plan.md)

## Ownership

`ResearchConversation` and `QuestionObservationArtifact` are owned by the Research bounded context. Provider invocation is outside the Research domain model. Domain records contain no SDK-specific request, response, or configuration types.

## Entities and Relationships

```text
ResearchQuestion (existing)
    1 ───── 0..* ResearchConversation.SourceQuestionId

ResearchConversation
    1 ───── 1..* ResearchConversationMessage
    1 ───── 0..* SharedContextReference
    1 ───── 0..* QuestionObservationArtifact

ResearchConversationMessage
    1 ───── 0..* pending formulation proposals (message payload; not artifacts)

QuestionObservationArtifact
    1 ───── 0..* FormulationEvidence
    1 ───── 0..* RelatedResearchQuestion
```

All relationships are within Research. A source question is referenced by identity and is never mutated by a conversation or an approved artifact.

## `ResearchConversation` Aggregate

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Stable conversation identity. |
| `SourceQuestionId` | `Guid?` | No | Optional existing Research question; no changes to the question are made through this relationship. |
| `Status` | `ResearchConversationStatus` | Yes | `Open`, `InProgress`, or `Completed`. |
| `Outcome` | `ResearchConversationOutcome?` | No | Latest terminal outcome: `DraftsReady` or `NotWorthPursuing`. Retained as history when resumed until a later terminal outcome replaces it. |
| `OutcomeRationale` | `string?` | Conditional | Required for `NotWorthPursuing`; presented as a recommendation, not an established fact. |
| `InitialRawInput` | `string?` | No | Exact initial user text, including whitespace, formatting, language, and script. Null until the first idea message is submitted. |
| `CreatedAt` / `UpdatedAt` | `DateTime` UTC | Yes | Updated with successful conversation changes. |
| `Messages` | Child collection | Yes | Ordered by persisted sequence; retains user and agent turns. |
| `SharedContextReferences` | Child collection | No | Only explicitly selected files and researcher-submitted URLs. |

### Lifecycle

| Operation | Status transition | Other effects |
|---|---|---|
| Create conversation | — → `Open` | Retain optional source question. |
| Begin exchange | `Open` → `InProgress` | Store the exact user message before requesting an agent turn. |
| Continue exchange | `InProgress` → `InProgress` | Append messages and explicitly shared context. |
| Agent concludes | `InProgress` → `Completed` | Set latest outcome and retain agent response/proposals. |
| Resume completed conversation | `Completed` → `InProgress` | Keep messages, shared-context references, and approved artifacts. |
| Approve/reject proposal | No status change | Approval creates exactly one artifact; rejection creates none. |

Persistence failures or agent failures do not perform a terminal transition.

## `ResearchConversationMessage`

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Identity of the persisted message. |
| `ConversationId` | `Guid` | Yes | Parent conversation. |
| `Sequence` | `long` | Yes | Monotonic ordering within the conversation; unique with `ConversationId`. |
| `Role` | `ResearchConversationMessageRole` | Yes | `Researcher` or `Agent`. |
| `Content` | `string` | Yes | Verbatim researcher text or agent response text. |
| `CreatedAt` | `DateTime` UTC | Yes | Message creation time. |
| `ProposalPayload` | Typed nullable payload | No | Structured proposal(s) carried by an agent message for review. Not a persisted artifact and has no artifact identity. |

The first researcher idea message also supplies `InitialRawInput`. Proposal payloads use a separate `ProposalId` for approval correlation; that identifier MUST NOT be reused as the approved artifact's `Id`.

## `SharedContextReference`

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Stable reference identity. |
| `ConversationId` | `Guid` | Yes | Parent conversation. |
| `Kind` | Enum | Yes | `UploadedTextFile` or `UserProvidedUrl`. |
| `DisplayName` | `string` | Conditional | User-facing filename or URL. |
| `OriginalUrl` | `string?` | Conditional | Exact user-submitted HTTP(S) URL. |
| `StorageKey` | `string?` | Conditional | Generated opaque key for locally stored source bytes or fetched text snapshot; never a user-controlled path. |
| `MediaType` | `string` | Yes | Verified/accepted media type. |
| `SizeBytes` | `long` | Yes | Enforced against documented limits. |
| `ContentHash` | `string` | Yes | Digest for content integrity and duplicate verification. |
| `ExtractionStatus` | Enum | Yes | `Ready`, `Unsupported`, or `Failed`; unsupported or failed content is never silently passed to the agent. |
| `CreatedAt` | `DateTime` UTC | Yes | When the context was added. |

Only UTF-8 plain text and Markdown files are accepted initially, up to 5 MiB per file. User-provided URLs are restricted to HTTP(S), readable text media types, and a 2 MiB response limit. The UI must communicate these constraints. URL redirects and resolved addresses are revalidated; local, private, link-local, and loopback destinations are blocked.

## `QuestionObservationArtifact` Aggregate

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes, after approval | Stable persisted-artifact identity; assigned only during approval. |
| `ArtifactName` | `string` | Yes | Researcher-approved identity/name. |
| `SourceConversationId` | `Guid` | Yes | Conversation that produced the proposal. |
| `ProposalId` | `Guid` | Yes | Correlates approval with one proposal; unique within the conversation. |
| `SourceQuestionId` | `Guid?` | No | Optional original question; immutable through this workflow. |
| `StorageLocation` | `string` | Yes | Researcher-approved logical location. |
| `ApprovedAt` | `DateTime` UTC | Yes | Approval timestamp. |
| `RawInput` | `string` | Yes | Exact initial free-form input. |
| `CoreObservationQuestion` | `string` | Yes | Output section 2. |
| `Context` | `string` | Yes | Output section 3. |
| `EvidenceItems` | Child collection | No | Existing evidence and provenance/status shown in sections 4 and 5. |
| `AssumptionsInterpretations` | `string` | Yes | Output section 6. |
| `Unknowns` | `string` | Yes | Output section 7. |
| `PrimaryResearchQuestion` | `string` | Yes | Exactly one primary, scoped question. |
| `RelatedQuestions` | Child collection | No | Separate related-but-independent questions; never merged into the primary question. |
| `Scope` | `string` | Yes | Output section 10. |
| `OpenClarifications` | `string` | Yes | Output section 11. |

The renderer presents these fields in the exact contract order:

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

`FormulationEvidence` records the claim, provenance category (`UserReported`, `FirstHand`, or `Traceable`), and a named user-shared or Certus source reference where applicable. User-reported evidence must never be labelled independently verified. Related questions are stored as distinct child records.

## Persistence Invariants

- A proposal payload in a conversation message is not an artifact record.
- Approval validates the selected proposal, artifact name, and storage location, then persists the artifact and conversation relationship in one database transaction.
- A unique constraint on `(SourceConversationId, ProposalId)` prevents duplicate approval from creating duplicate artifacts.
- Rejection creates no artifact and does not change conversation lifecycle status.
- Conversation completion is independent of proposal approval.
- Existing source questions are not updated by conversation or artifact persistence.
- Shared content is retained under the configured local data root, while the database stores only generated storage keys and metadata.
- Delete behavior for linked source questions and conversations uses restrictive relationships; deletion workflows are not part of this feature.
