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
    1 ───── 0..* ResearchConversationProposal (proposals; not artifacts)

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
| `Proposals` | Child collection | No | Structured proposals carried by an agent message for review. Proposals are not persisted artifacts. |

The first researcher idea message also supplies `InitialRawInput`.

## `ResearchConversationProposal`

A proposal is durable conversation content that supports review after reload; it is not a registered Question / Observation artifact. Its `ProposalId` is only an approval-correlation identifier and MUST NOT be reused as the artifact's `Id`.

| Property | Type | Required | Rules |
|---|---|---:|---|
| `ProposalId` | `Guid` | Yes | Unique within the conversation; not an artifact identity. |
| `ConversationId` | `Guid` | Yes | Parent conversation. |
| `MessageId` | `Guid` | Yes | Agent message that presented the proposal. |
| `Payload` | `QuestionObservationContent` | Yes | Contains the eleven sections and meets the formulation contract before readiness is `ReadyForReview`. |
| `Readiness` | Enum | Yes | `ReadyForReview` or `NeedsClarification`. |
| `BlockingClarification` | `string?` | Conditional | Required when readiness is `NeedsClarification`; otherwise null. |
| `ReviewStatus` | Enum | Yes | `Pending`, `Approved`, or `Rejected`; initialized as `Pending`. |
| `ApprovedArtifactId` | `Guid?` | Conditional | Set only when review status is `Approved`; points to the artifact created in the same transaction. |

The database enforces uniqueness of `(ConversationId, ProposalId)`. Rejecting a proposal changes its review status but does not create an artifact or change the conversation lifecycle.

## `QuestionObservationContent`

This value object is shared by a proposal's `Payload` and an approved artifact's `Content`. It is the typed representation of the eleven-section formulation contract.

| Property | Type | Required | Rules |
|---|---|---:|---|
| `RawInput` | `string` | Yes | Exact initial free-form input, including language, script, wording, and formatting. |
| `CoreObservationQuestion` | `string` | Yes | Section 2; state the core observation/question without adding unsupported claims. |
| `Context` | `string` | Yes | Section 3; distinguish supplied context from inference. |
| `EvidenceItems` | Collection of `QuestionObservationEvidence` | Yes | Sections 4 and 5; each item identifies claim and provenance/status. May be empty when none is supplied. |
| `AssumptionsInterpretations` | `string` | Yes | Section 6; keep assumptions and interpretations distinct from evidence. |
| `Unknowns` | `string` | Yes | Section 7; identify material unknowns. |
| `PrimaryResearchQuestion` | `string` | Yes | Section 8; exactly one specific, answerable, scoped primary question. |
| `RelatedQuestions` | Collection of `string` | Yes | Section 9; related independent questions, never merged into the primary question. May be empty. |
| `Scope` | `string` | Yes | Section 10; state the research scope. |
| `OpenClarifications` | `string` | Yes | Section 11; state unresolved clarifications or that none remain. |

### `QuestionObservationEvidence`

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Claim` | `string` | Yes | Concise evidence statement; do not turn assumptions into evidence. |
| `Provenance` | `EvidenceProvenance` | Yes | `UserReported`, `FirstHand`, or `Traceable`. User-reported information is never independently verified. |
| `SourceReference` | `string?` | Conditional | Required for `Traceable`; names the user-shared source or Certus artifact. |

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

Only UTF-8 plain text and Markdown files are accepted initially, up to 5 MiB per file. User-provided URLs are restricted to HTTP(S), readable text media types, and a 2 MiB response limit, with a 15-second total timeout and at most five redirects. The UI must communicate these constraints. URL redirects and resolved addresses are revalidated; local, private, link-local, and loopback destinations are blocked. Uploaded files and fetched snapshots remain in the configured local storage root until that root is manually removed; no per-file or per-conversation deletion UI is included.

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
| `Content` | `QuestionObservationContent` | Yes | Immutable approved content with all eleven sections. |

The renderer presents `Content` in the exact contract order:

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

## `FormulationEvidence`

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Stable evidence-item identity. |
| `ArtifactId` | `Guid` | Yes | Parent Question / Observation artifact. |
| `Claim` | `string` | Yes | Concise evidence statement; do not turn assumptions into evidence. |
| `Provenance` | Enum | Yes | `UserReported`, `FirstHand`, or `Traceable`. User-reported information is never independently verified. |
| `SourceReference` | `string?` | Conditional | Required for `Traceable`; names the user-shared source or Certus artifact. |

## `RelatedResearchQuestion`

| Property | Type | Required | Rules |
|---|---|---:|---|
| `Id` | `Guid` | Yes | Stable related-question identity. |
| `ArtifactId` | `Guid` | Yes | Parent Question / Observation artifact. |
| `QuestionText` | `string` | Yes | A distinct related inquiry; never merged into the primary research question. |

## Persistence Invariants

- A `ResearchConversationProposal` is conversation content, not an artifact record.
- Approval validates the selected proposal, artifact name, and storage location, then persists the artifact and updates the proposal relationship in one database transaction.
- A unique constraint on `(SourceConversationId, ProposalId)` prevents duplicate approval from creating duplicate artifacts.
- Rejection creates no artifact and does not change conversation lifecycle status.
- Conversation completion is independent of proposal approval.
- Existing source questions are not updated by conversation or artifact persistence.
- Shared content is retained under the configured local data root, while the database stores only generated storage keys and metadata.
- Delete behavior for linked source questions and conversations uses restrictive relationships; deletion workflows are not part of this feature.
