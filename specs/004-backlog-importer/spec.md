# Feature Specification: GitHub Backlog Importer

**Feature Branch**: `004-backlog-importer`

**Created**: 2026-12-05

**Status**: Approved

**Input**: GitHub Issue #36 — Backlog Importer. Import the approved Certus Epic and Feature backlog from `docs/backlog/certus-backlog.yaml` into the existing Certus GitHub repository and Project.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Preview the Approved Backlog Transfer (Priority: P1)

As an authorized repository maintainer, I want to preview every planned backlog operation without changing GitHub or the YAML file so that I can review the import safely before any write.

**Why this priority**: Preview is the primary safety boundary for the initial transfer and prevents unintended changes.

**Independent Test**: Run preview against the current backlog and GitHub state, then verify that no Issue or YAML mapping changes and the report identifies create, unchanged, resume, invalid, and conflict items.

**Acceptance Scenarios**:

1. **Given** valid backlog YAML and available GitHub state, **When** preview is selected, **Then** the system reports the planned operations for every valid item without writing to GitHub or YAML.
2. **Given** structurally invalid YAML, **When** preview is selected, **Then** the system reports all structural errors and performs no GitHub write.
3. **Given** a valid backlog item already represented by an exact stable identity marker, **When** preview is selected, **Then** the item is reported as already imported or resumable without being selected for duplicate creation.

---

### User Story 2 - Apply the Backlog with Explicit Confirmation (Priority: P1)

As an authorized repository maintainer, I want apply mode to execute the approved preview plan only after explicit interactive confirmation so that I retain human control over the transfer.

**Why this priority**: Apply performs repository changes and must require deliberate approval.

**Independent Test**: Start apply, reject confirmation, accept confirmation, and verify that no write occurs until confirmation is accepted and that no operation proceeds beyond applicable validation and conflict rules.

**Acceptance Scenarios**:

1. **Given** apply mode, **When** the plan is complete and confirmation is not accepted, **Then** no GitHub or YAML write occurs.
2. **Given** apply mode and explicit interactive confirmation, **When** the operation begins, **Then** Epics are processed before dependent Features and operations follow the documented import order.
3. **Given** one independent item fails, **When** apply continues, **Then** other unrelated valid items are still processed and the terminal report records the failure.
4. **Given** a parent Epic fails or is otherwise unavailable, **When** apply reaches its child Features, **Then** those dependent Features are classified as `SKIPPED` and not created independently.
5. **Given** an ordinary dependency fails, **When** the otherwise valid item has an available parent Epic, **Then** that item is still eligible for processing and the dependency failure does not force a `SKIPPED` result.

---

### User Story 3 - Recover and Remain Idempotent (Priority: P1)

As an authorized repository maintainer, I want reruns to reuse existing Issues and resume only safe incomplete operations so that interrupted imports do not create duplicates or overwrite manual work.

**Why this priority**: Safe recovery is required for a repeatable, append-only initial transfer.

**Independent Test**: Repeat apply after full success, partial success, metadata ambiguity, or a mapped Issue without the correct marker and verify that each case follows the required duplicate, resume, or conflict behavior.

**Acceptance Scenarios**:

1. **Given** a repeated import, **When** all operations are complete, **Then** no duplicate Issue is created and no completed operation is repeated merely because a GitHub value changed later.
2. **Given** an interrupted import with incomplete but demonstrably safe operations, **When** apply reruns, **Then** only the incomplete operations are resumed.
3. **Given** recovery state that cannot prove whether a GitHub operation succeeded, **When** retrying could overwrite an intentional manual change, **Then** the item is reported as a conflict and left for human review.
4. **Given** an existing Issue with a matching stable marker, **When** rerun discovery occurs, **Then** it is reused regardless of title changes or title similarity with another item.

---

### User Story 4 - Validate and Map Every Backlog Item (Priority: P2)

As an authorized repository maintainer, I want the complete YAML structure and GitHub field configuration checked before applying changes so that invalid or mismatched items are not partially imported.

**Why this priority**: Structural correctness and field compatibility are prerequisites for a predictable repository update.

**Independent Test**: Supply valid and invalid YAML variants and verify structural validation, item-level invalidation, dependency handling, and field-option validation before and during apply.

**Acceptance Scenarios**:

1. **Given** an unsupported schema, duplicate ID, invalid type, missing title or description, unsupported priority or scope, invalid status, unresolved parent or dependency, dependency cycle, or invalid Issue mapping, **When** validation runs, **Then** the item or entire operation is reported invalid according to its structural scope and no invalid write occurs.
2. **Given** a null priority, **When** the item is created or configured, **Then** native Issue Priority remains unset.
3. **Given** valid `Epic`, `Feature`, and `parent` data, **When** apply reaches relationship creation, **Then** the Epic → Feature relationship is established using the official GitHub Sub-issues relationship.
4. **Given** a Feature with no parent, **When** apply completes, **Then** the Feature is imported without requiring a parent relationship.
5. **Given** Apply mode and a missing required GitHub permission or invalid environment prerequisite, **When** preflight runs, **Then** Apply stops before any GitHub change.

---

### Edge Cases

- Multiple Issues contain the exact same stable backlog-ID marker.
- An Issue number mapping points to an Issue whose body lacks or mismatches the exact stable marker.
- An existing imported Issue has missing or malformed importer-owned metadata.
- A stable marker exists on an Issue whose title or description differs from YAML.
- An item ID is removed from YAML after it was imported.
- A YAML item with an existing identity is changed after import.
- A mapped Issue is deleted or inaccessible.
- Project field options differ from the backlog values.
- GitHub operations succeed but the corresponding operation metadata or YAML Issue-number mapping cannot be persisted.
- A parent Epic is invalid or fails while one or more independent Epics and Features remain valid.
- A dependency is unresolved, cyclic, or points to an item invalidated by validation.
- An ordinary dependency item fails while the dependent item has a valid and available parent Epic.
- A required GitHub permission or environment prerequisite is missing during Apply preflight.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST provide preview and apply modes for the approved `certus-backlog.yaml` import.
- **FR-002**: Preview MUST read YAML and GitHub state and display the planned operations without writing to GitHub or YAML.
- **FR-003**: Apply MUST display the planned operations and require explicit interactive human confirmation before any write.
- **FR-004**: Apply MUST not provide a non-interactive confirmation bypass.
- **FR-005**: The system MUST validate the complete YAML structure before any GitHub write.
- **FR-006**: Structural validation MUST require a supported schema version, unique non-empty item IDs, supported `Epic` and `Feature` types, required non-empty titles and descriptions, supported or null priorities, valid configured Project statuses, supported scopes, resolved parent references, resolved dependency references, no self-dependencies or dependency cycles, and valid or null GitHub Issue numbers.
- **FR-007**: Structural errors MUST prevent the entire operation from writing to GitHub.
- **FR-008**: An item-level validation error MUST classify that item as `INVALID`. A Feature MUST be classified as `SKIPPED` only when its required parent Epic is invalid, failed, or otherwise unavailable. An invalid ordinary dependency MUST NOT automatically cause another otherwise valid item to become `SKIPPED`.
- **FR-009**: Every imported Issue MUST contain an exact stable identity marker derived from its immutable YAML item ID.
- **FR-010**: Discovery MUST use `github.issue_number` when populated, validate the exact marker on that Issue, and otherwise search Issues by exact stable marker.
- **FR-011**: Discovery MUST reuse exactly one marker match and MUST not infer identity from title similarity.
- **FR-012**: Discovery with zero marker matches MUST permit creation of a new Issue; discovery with multiple matches MUST report a conflict and select no Issue.
- **FR-013**: An Issue number mapping that points to an Issue with a missing or mismatched stable marker MUST be reported as a conflict requiring human review.
- **FR-014**: Existing importer metadata that is missing or malformed on an existing imported Issue MUST be reported as a conflict requiring human review.
- **FR-015**: Each imported Issue MUST carry separate importer-owned operation metadata that records the completion state of Issue creation, native field configuration, Project membership, Project Status, and parent relationship.
- **FR-016**: Completed operations MUST not be repeated merely because a later GitHub field is manually changed or cleared.
- **FR-017**: Incomplete operations MAY be resumed only when the current GitHub state demonstrates that the operation is incomplete and retrying it is safe.
- **FR-018**: When a pending operation's outcome cannot be established reliably and retrying could overwrite an intentional manual change, the system MUST report a conflict instead of retrying automatically.
- **FR-019**: Apply MUST process Epics before Features, and Features only after a valid parent Epic exists. The `parent` field controls the official Epic → Feature Sub-issues relationship and is the Feature processing prerequisite; `dependencies` MUST be validated and preserved in the Issue body but MUST NOT determine import ordering or create GitHub relationships.
- **FR-020**: Apply MUST set native GitHub Issue Type and native Issue Priority, add each Issue to the existing Certus Project, set Project Status, and establish official Epic → Feature Sub-issues relationships.
- **FR-021**: A null priority MUST leave native Issue Priority unset.
- **FR-022**: All imported Issues MUST be members of the existing Certus Project.
- **FR-023**: The system MUST validate configured GitHub field options and MUST not modify existing Project settings.
- **FR-024**: Apply MUST map YAML `id` to the stable identity marker, `title` to Issue title, `description` to the main Issue body, `type` to native Issue Type, `priority` to native Issue Priority, `status` to Project Status, `parent` to the official Sub-issues relationship, `dependencies` and `scope` to preserved Issue-body content, `source` to a Sources section, and `github.issue_number` to the Issue number mapping. Dependencies MUST remain body metadata only and MUST NOT create or require GitHub relationships.
- **FR-025**: The system MUST preserve an existing Issue's user-authored title and description and MUST never replace manual GitHub content.
- **FR-026**: Existing Issue fields and relationships MUST be changed only for operations that remain pending in importer metadata and demonstrably require completion.
- **FR-027**: The system MUST detect and report differences between existing GitHub values and changed YAML values rather than silently correcting existing Issues.
- **FR-028**: The system MUST not delete or archive a GitHub Issue when its YAML item is removed.
- **FR-029**: The system MUST not update an existing Issue or existing manual field because an imported YAML item is changed.
- **FR-030**: A change to an existing stable ID MUST be unsupported: item IDs are immutable once imported.
- **FR-031**: The system MUST persist a successfully created Issue number immediately in the YAML mapping before later operations continue.
- **FR-032**: Persisted operation metadata MUST be updated after each successful operation where technically possible.
- **FR-033**: Metadata updates MUST update only an importer-owned delimited block and preserve the remainder of the Issue body.
- **FR-034**: The system MUST not delete successfully created Issues when a later operation fails.
- **FR-035**: A failed independent item MUST not prevent unrelated valid items from processing.
- **FR-036**: The system MUST classify dependent Features as `SKIPPED` and not create them when their required parent Epic is invalid, fails, or is otherwise unavailable.
- **FR-037**: The system MUST report each item with exactly one of `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID`.
- **FR-038**: The terminal report MUST include counts for each classification, including `SKIPPED`, item failure or skip causes, and links to created Issues.
- **FR-039**: The initial implementation MUST not introduce a separate database or elaborate logging infrastructure.
- **FR-040**: The approved input backlog MUST remain append-only as an import definition and MUST not become a two-way synchronization source.
- **FR-041**: Before the first GitHub write, Apply MUST verify all required environmental prerequisites: required GitHub permissions; repository and existing Certus Project accessibility; native Issue Type configuration for `Epic` and `Feature`; native Issue Priority field availability and supported options; Project Status field availability and supported options; and the ability to add Project items and establish Sub-issues relationships.
- **FR-042**: Preflight MUST verify every required environmental prerequisite that can be checked before the first GitHub write. If a prerequisite is unavailable or invalid, Apply MUST stop before making any GitHub changes. Preflight MUST not claim to guarantee the success of any GitHub operation that occurs after it completes.
- **FR-043**: Preflight success MUST not change how runtime GitHub failures are handled: independent-item failures MUST continue under the existing failure and recovery rules, while only invalid, failed, or unavailable required parent Epics MUST cause dependent Features to be classified as `SKIPPED`.
- **FR-044**: Failure of an ordinary `dependencies` entry MUST NOT automatically prevent an otherwise valid item with an available parent Epic from being processed.

### Key Entities *(include if feature involves data)*

- **Backlog Item**: An approved Epic or Feature with stable ID, title, description, type, priority, scope, status, optional parent, dependencies, sources, and optional mapped Issue number.
- **Stable Identity Marker**: An Issue-body marker containing an immutable YAML item ID and used as the authoritative identity for discovery.
- **Importer Operation Metadata**: A delimited Issue-body block owned by the importer that records completion state for Issue creation, native fields, Project membership, Project Status, and parent relationship.
- **GitHub Issue**: The repository object representing an imported Epic or Feature.
- **Certus GitHub Project**: The existing Project that must contain every imported Issue and provide lifecycle Status values.
- **Epic → Feature Relationship**: The official GitHub Sub-issues relationship linking a parent Epic to a Feature.
- **Import Result**: A per-item classification of `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID`, including counts and failure causes.

## Acceptance Criteria

- [ ] AC-001: Given Preview mode, when a plan is prepared, then no GitHub or YAML write occurs.
- [ ] AC-002: Given Apply mode, when confirmation is not accepted explicitly, then no write occurs.
- [ ] AC-003: Given complete structural validation, when any structural error exists, then no GitHub write occurs.
- [ ] AC-004: Given an independent item failure, when valid unrelated items exist, then those items continue to process and the failure is reported.
- [ ] AC-005: Given an invalid, failed, or unavailable required parent Epic, when its dependent Features are reached, then those Features are classified as `SKIPPED` and are not created.
- [ ] AC-006: Given a complete rerun, when exact stable identities are present, then no duplicate Issue is created.
- [ ] AC-007: Given existing Issues, when discovery runs, then identity is established only by exact stable-ID markers.
- [ ] AC-008: Given ambiguous identity or unsafe recovery, when retry could overwrite manual intent, then a conflict is reported for human review.
- [ ] AC-009: Given successful Issue creation, when creation completes, then the Issue number is persisted immediately or a recovery conflict is reported.
- [ ] AC-010: Given existing manually edited GitHub content, when reruns or recovery execute, then it is not silently overwritten.
- [ ] AC-011: Given valid imported items, when apply completes, then all Issues are in the Certus Project with required fields and official Epic → Feature relationships.
- [ ] AC-012: Given the approved behavior, when automated tests are run, then validation, discovery, import ordering, idempotency, and recovery scenarios are covered.
- [ ] AC-013: Given Apply mode, when any required GitHub permission or environment prerequisite is unavailable or invalid, then preflight stops before the first GitHub change.
- [ ] AC-014: Given a valid item whose ordinary dependency fails, when the item's required parent Epic is available, then the item remains eligible for import and is not classified as `SKIPPED`.

## Test Mapping

| Acceptance Criteria | Planned Test Area | Planned Test Scenario |
|---|---|---|
| AC-001 | Backlog importer validation and preview tests | Preview leaves GitHub and YAML unchanged |
| AC-002 | Backlog importer apply tests | Apply requires explicit interactive confirmation |
| AC-003 | Backlog importer validation tests | Invalid structural YAML prevents all writes |
| AC-004 | Backlog importer recovery and ordering tests | Independent failures do not stop unrelated items |
| AC-005 | Backlog importer recovery and ordering tests | Invalid, failed, or unavailable parent Epic yields `SKIPPED` Features |
| AC-006 | Backlog importer discovery and idempotency tests | Repeated import creates no duplicates |
| AC-007 | Backlog importer discovery tests | Exact marker reuse; title-only mismatch is rejected |
| AC-008 | Backlog importer conflict tests | Ambiguous identity and unsafe recovery become conflicts |
| AC-009 | Backlog importer recovery tests | Issue-number mapping persists immediately after creation |
| AC-010 | Backlog importer conflict tests | Manual Issue content is preserved |
| AC-011 | Backlog importer field and relationship tests | Project membership, fields, status, and Sub-issues are configured |
| AC-012 | Backlog importer test suite | Validation, discovery, ordering, idempotency, and recovery coverage |
| AC-013 | Backlog importer preflight tests | Missing permission or invalid prerequisite stops Apply before writes |
| AC-014 | Backlog importer dependency semantics tests | Ordinary dependency failure does not skip an otherwise valid item |

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Preview produces a complete plan and performs zero GitHub mutations and zero YAML mutations for 100% of preview executions.
- **SC-002**: Apply performs zero writes until the maintainer explicitly confirms interactively.
- **SC-003**: Structural validation rejects invalid complete imports before the first GitHub write.
- **SC-004**: Rerunning against a fully imported backlog creates zero duplicate Issues.
- **SC-005**: Every mapped or discovered imported Issue is reused only when the exact stable marker is present; title-only or fuzzy matches are never accepted.
- **SC-006**: An interrupted apply can resume every safe incomplete operation and reports all unsafe or ambiguous cases as conflicts.
- **SC-007**: An invalid, failed, or unavailable Epic prevents creation or relationship setup for 100% of its dependent Features, and 100% of those Features are classified as `SKIPPED`.
- **SC-008**: A failure in an independent item does not stop processing of unrelated valid items.
- **SC-009**: All successful Issue creations result in an immediately persisted Issue-number mapping or a clearly reported recovery conflict.
- **SC-010**: Existing user-authored Issue content remains unchanged across reruns and recovery, with zero silent overwrites.
- **SC-011**: 100% of successfully processed items are in the existing Project with the configured Status and native field values or the explicitly unset/null priority state.
- **SC-012**: The terminal report includes an accurate status for every backlog item and every successfully created Issue link.
- **SC-013**: Apply preflight identifies every unavailable required permission or invalid prerequisite and prevents 100% of GitHub writes when preflight fails.
- **SC-014**: Every Feature whose required parent Epic is invalid, failed, or unavailable is classified as `SKIPPED`, while an otherwise valid item with only an ordinary failed dependency remains eligible for processing.

## Assumptions

- The existing Certus GitHub repository and Certus Project are the only repository and Project in scope.
- GitHub Issue Types `Epic` and `Feature`, the native Issue Priority field, Project Status, and Sub-issues relationships are already configured or will be verified before apply.
- GitHub authentication and permission requirements for Issue creation and field updates are available to the maintainer.
- The YAML file at `docs/backlog/certus-backlog.yaml` is the approved initial interchange definition and is not continuously synchronized.
- Preview and apply operate on the complete backlog, rather than a separate subset or partial file.
- Structural validation stops all writes. Item-level validation errors classify the affected item as `INVALID`; a dependent Feature is classified as `SKIPPED` only if its required parent Epic is invalid, failed, or unavailable. Ordinary dependency failures do not cause that classification.
- Human review resolves all reported conflicts; the importer does not infer a safe manual resolution.
- The existing GitHub Project Status option spelling is `Canceled` and Project Status values are `Backlog`, `Ready`, `In Progress`, `In Review`, `Done`, and `Canceled`.
- Native Issue Priority values are `Urgent`, `High`, `Medium`, and `Low`; `null` means leave Priority unset.
- Supported backlog scopes are `mandatory-release-1`, `high-priority-non-gating`, and `later-release`.

## Out of Scope

- Continuous or bidirectional YAML/GitHub synchronization.
- Updating existing Issue titles, descriptions, or manually maintained fields from YAML.
- Deleting or archiving Issues after YAML item removal.
- Importing Tasks, Bugs, Chores, or Spikes.
- Editing the backlog YAML through GitHub or creating a general Project-management framework.
- Changing GitHub Project or account field configuration.
- Introducing a separate database or elaborate logging/reporting system.
- Selecting or importing a backlog subset outside the approved YAML file.

## Required vs Implementation Recommendations

### Required Behavior

The Preview/Apply safety model, GitHub preflight, validation, stable identity, idempotency, recovery, conflict handling, field mapping, Project membership, Epic → Feature relationships, dependency semantics, append-only behavior, and terminal reporting are required because they are approved scope and acceptance criteria.

### Implementation Recommendations

The approved technical direction recommends a standalone .NET 10 console application under `tools/Certus.BacklogImporter`, YamlDotNet for YAML parsing, ordinary C# validation, GitHub CLI authentication and `gh api` where needed, and xUnit with mocked GitHub interactions. These choices are recommendations, not additional product requirements.

## Unresolved Technical Questions

- What exact GitHub API or CLI operations expose native Issue Type and native Priority updates while preserving other Issue content and operation metadata?
- What is the native Priority Issue Field ID and option configuration, and how will it be distinguished from the separate Project Priority field?
- What permissions does the authenticated importer user require for Issue creation, Issue fields, Project membership/status, and Sub-issues operations?
- How should operation metadata be parsed and updated atomically enough to support recovery while preserving the rest of the Issue body?
- How can the system prove that a GitHub operation completed when the following metadata update fails?
- What YAML persistence mechanism can update `github.issue_number` immediately without losing unrelated YAML content or formatting?
- Does the repository's CI environment provide a .NET 10 SDK for building and testing the standalone tool, or must the workflow be updated separately?
