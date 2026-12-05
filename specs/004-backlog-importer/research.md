# Research: GitHub Backlog Importer

**Feature**: [spec.md](./spec.md)
**Plan**: [plan.md](./plan.md)

## Decisions

### Use a standalone .NET 10 console tool

- **Decision**: Implement `tools/Certus.BacklogImporter` as a standalone console application.
- **Rationale**: The approved specification recommends this shape and it isolates privileged GitHub writes from the runtime Dashboard.
- **Alternatives considered**: Directly modifying GitHub from a Dashboard page was rejected because it would create runtime credentials and an unsafe interactive mutation path.

### Use YamlDotNet with a typed YAML model

- **Decision**: Parse with YamlDotNet and represent `schema_version`, item fields, and `github.issue_number` explicitly.
- **Rationale**: YamlDotNet is the approved recommendation and supports unknown/additional-field detection needed for schema validation.
- **Alternatives considered**: Hand parsing was rejected as error-prone; permissive deserialization was rejected because unsupported schema data must prevent writes.

### Use GitHub CLI plus REST/GraphQL boundaries

- **Decision**: Resolve and execute GitHub operations through an authenticated `IGitHubClient` implementation that invokes `gh api`. Use REST for Issues/native issue fields/Sub-issues and GraphQL for Project metadata/addition/Status.
- **Rationale**: The repository already has `gh`, and REST GraphQL cover native Issue Types, native issue fields, Project fields, and Sub-issues.
- **Alternatives considered**: Direct HTTP with a separate token manager was rejected for this feature because `gh` already provides maintained authentication and an established local workflow.

### Native Issue Type update

- **Decision**: Preflight resolves enabled repository/owner Issue Types and require `Epic` and `Feature`; apply uses `UpdateIssueIssueTypeInput`/`updateIssueIssueType` with each Issue node ID and Issue Type node ID.
- **Rationale**: Repository inspection confirmed that both Issue Types exist and GraphQL exposes `updateIssueIssueType`.
- **Alternatives considered**: Labels or title prefixes were rejected because native Issue Type is required.

### Native Issue Priority

- **Decision**: Use the owner-native Issue Field API: list owner issue fields, require a single-select field named `Priority`, validate `Urgent`, `High`, `Medium`, and `Low`, and set values through `POST /repos/{owner}/{repo}/issues/{issue_number}/issue-field-values`.
- **Rationale**: GitHub REST issue-field APIs are the supported way to list and set native issue fields. Adding a Project Priority field would not satisfy native Issue Priority.
- **Alternatives considered**: Using only a Project custom field was rejected; silently clearing Priority for non-null values was rejected.

### Independent native-field metadata

- **Decision**: Track native Issue Type and native Priority as separate `issue_type` and `native_priority` operations.
- **Rationale**: GitHub exposes these operations through separate APIs and they can fail independently. Independent state permits a successful Issue Type update to remain completed while native Priority is retried or reported as a conflict.
- **Recovery**: Read the live Issue Type and native Priority before each pending retry. Completed values are not repeated. If the live value proves the operation was not applied, retry only when that operation's value is still unset or otherwise demonstrably safe to set. If a manual value differs and the outcome is ambiguous, report `CONFLICT` instead of overwriting it.

### Project operations

- **Decision**: Query the user/organization Project, require the existing `Certus` Project, and validate `Status` plus configured options exactly. Add each Issue through `addProjectV2ItemById`, then set Status through `updateProjectV2ItemFieldValue`. Do not mutate Project settings.
- **Rationale**: The live Certus Project is Project 2 and exposes the required Status options. GraphQL is the supported Project mutation API.
- **Alternatives considered**: `gh project item-add` was rejected as less testable and less explicit than a typed GraphQL boundary.

### Sub-issues relationship

- **Decision**: Resolve the parent Epic and child Feature records. Call `POST /repos/{owner}/{repo}/issues/{parentIssueNumber}/sub_issues` with `sub_issue_id` set to the child's numeric REST database ID.
- **Rationale**: The Sub-issues endpoint requires the parent REST Issue number in the path and the child's numeric REST database ID in `sub_issue_id`; a GraphQL Node ID or Issue number is not a substitute for the child database ID.
- **Data requirement**: `GitHubIssue` stores `DatabaseId`/`RestIssueId`, `Number`, and `NodeId` separately. `DatabaseId` is populated from the REST Issue response or issue lookup; `NodeId` is retained for GraphQL operations.
- **Alternatives considered**: Project Parent issue fields or body references were rejected because they do not establish the official Sub-issues relationship.

### Stable identity and discovery

- **Decision**: Use an exact delimited marker derived from the immutable YAML ID, for example `<!-- certus-backlog-id: E1.2 -->`. Search Issue bodies for exact marker text and never title-match.
- **Rationale**: Stable markers distinguish identity from mutable YAML/GitHub content.
- **Alternatives considered**: Title similarity and Issue-number-only discovery were rejected.

### Importer-owned metadata block

- **Decision**: Maintain a delimited Markdown block containing separate completion records for Issue creation, Issue Type, native Priority, Project membership, Project Status, and parent relationship. Replace only that block using a parsed begin/end pair.
- **Rationale**: Separate operation state supports completed-operation idempotency and safe partial recovery while preserving manual body content.
- **Alternatives considered**: A single complete-import flag was rejected because it cannot resume a failed later operation.

### Operation outcomes and conflict recovery

- **Decision**: Preserve completion metadata. A known successful operation is never repeated. Pending operations resume only when the live GitHub state proves incompleteness and the retry cannot overwrite a manual change. If success or manual intent is ambiguous, classify `CONFLICT`.
- **Rationale**: This implements the safe recovery requirements without guessing an outcome.
- **Alternatives considered**: Retries based only on metadata or timestamps were rejected as unsafe.

### YAML Issue-number persistence

- **Decision**: After confirmed Issue creation, update only the matching item's `github.issue_number` scalar. Use YamlDotNet to parse and validate the complete document, locate the item mapping by the immutable `id` scalar, locate its nested `github.issue_number` scalar, and replace only that scalar's source text range with the positive decimal Issue number. Preserve the remainder of the file byte-for-byte.
- **Rationale**: YamlDotNet supplies parsed item boundaries and source marks while a direct scalar-span replacement avoids reserialization and therefore preserves unrelated key order, list ordering, comments, whitespace, quotes, and line endings. The update is written atomically by creating a sibling temporary file, flushing and disposing it, and using `File.Replace` when supported, with same-directory copy-and-rename as a documented fallback.
- **Limitation**: Exact byte-for-byte preservation is guaranteed for the approved block-style input only if YamlDotNet exposes a usable source index for the `issue_number` scalar and the same scalar exists as a plain or quoted scalar. YAML aliases or flow-style scalar representations are outside the approved backlog shape and must fail structural validation rather than be edited.
- **Fallback**: If source marks are unavailable or unusable in the chosen YamlDotNet version, use a line-oriented scanner limited to the parsed item's mapping block and replace only the exact `issue_number:` scalar line. It must reject ambiguous/multiline/alias representations and use the same atomic sibling-file replacement. This fallback is the safest minimal alternative, not a reserialization.
- **Rationale**: The YAML mapping is the first recovery aid after exact marker discovery, and the spec requires immediate persistence.
- **Tests**: Verify comments, blank lines, item and key ordering, quote style, CRLF/LF line endings, and unrelated scalar values remain unchanged; verify only the selected item's scalar value changes; verify a missing, duplicate, alias, or multiline `issue_number` value fails safely; and verify no file replacement occurs on parse or pre-write failure.
- **Alternatives considered**: A separate database or external log was rejected.

### Preflight

- **Decision**: Before the first write, perform read-only checks for authentication and token identity, repository access, Project visibility, enabled Issue Types, native Issue Field availability/options, Project Status field/options, and the ability to resolve existing Project items and Sub-issues state.
- **Least privileges**: Issue creation and body updates require repository Issues write; native Issue Type updates require the issue update capability corresponding to Issues write; setting native Issue Field values requires repository Issues write; Project membership and Status updates require Projects read/write; Sub-issues relationship creation requires Issues write. Listing owner-native Issue Fields requires the fine-grained user permission `Issue Fields: read`.
- **Limitation**: Preflight can verify accessible configuration and, where the API supports it, token/permission metadata. It cannot guarantee that a later mutation will succeed: repository rules, API changes, resource state, secondary limits, and operation-specific authorization may still produce a 403 or another runtime failure.
- **No test mutation**: Preflight must not create, update, add, or delete a GitHub resource. Repository administrator access is not required where the minimum operation permissions above are sufficient.
- **Rationale**: Preflight reduces avoidable partial application and satisfies the required checks that can be performed read-only.
- **Alternatives considered**: Blanket repository admin access or a test write was rejected because neither is necessary for least privilege and a test mutation would violate Preview/Preflight safety.

## Open Implementation Notes

- Classic PAT scopes: listing user-owned native issue fields may require `read:user`; setting issue field values requires repository push access, and user Project operations may require `read:project`/`project`. The exact native-field scope requirements must be reported and verified at runtime.
- Fine-grained PAT permissions: listing owner-native Issue Fields requires the user permission `Issue Fields: read`. Setting Issue Field values requires the repository permission `Issues: write` (or another permission formally supported by GitHub for that operation). Project operations require Projects read/write. Do not infer owner-native Issue Field listing permission from repository Issues permissions.
- Preflight must distinguish classic and fine-grained token constraints. It must report unavailable prerequisites and stop before the first write, but it must not claim to guarantee future mutation success.
- Native Issue Field options and owner field availability must be queried at runtime; do not hardcode field IDs.
- Runtime 403 or other mutation failures remain per-item failures under the approved failure and recovery behavior. Independent operations retain their own state, and an item result or conflict is reported rather than silently retried. Parent Epic failures alone skip dependent Features; ordinary dependency failures do not.
