# Data Model: GitHub Backlog Importer

**Feature**: [spec.md](./spec.md)
**Plan**: [plan.md](./plan.md)

## BacklogDocument

| Property | Type | Rules |
|---|---|---|
| `SchemaVersion` | integer | Must equal `1`. |
| `Product` | string | Must equal `Certus` for the approved import. |
| `Items` | collection | At least one item; IDs unique and non-empty. |

## BacklogItem

| Property | Type | Rules |
|---|---|---|
| `Id` | string | Immutable once represented by an existing marker; unique; non-empty. |
| `Type` | enum | `Epic` or `Feature`. |
| `Title` | string | Non-empty title. |
| `Description` | string | Non-empty main body description. |
| `Priority` | string? | `Urgent`, `High`, `Medium`, `Low`, or null. |
| `Scope` | string | One approved scope value. |
| `Status` | string | One Project Status option. |
| `Parent` | string? | Existing item ID; parent must be an Epic for a Feature. |
| `Dependencies` | string[] | Existing item IDs; no self/cycles; body metadata only. |
| `Source` | string[] | Preserved in Sources section. |
| `GitHub.IssueNumber` | integer? | Valid positive issue number or null. |

## StableIdentityMarker

Exact marker form:

```text
<!-- certus-backlog-id: <IMMUTABLE_ID> -->
```

The marker is authoritative. A mapped Issue must contain the exact expected marker. Discovery with zero exact matches permits creation. Multiple exact matches is a conflict.

## ImporterOperationMetadata

Stored in a separate delimited Issue-body block:

```text
<!-- certus-importer-meta:start -->
issue_created: true
issue_type: pending
native_priority: pending
project_membership: pending
project_status: pending
parent_relationship: pending
<!-- certus-importer-meta:end -->
```

Allowed states: `pending`, `completed`, `failed`, or `conflict`. `issue_created` is recorded through the Issue number mapping/marker recovery as an operation with completion evidence. `issue_type` and `native_priority` are independent operations and may therefore have different states, for example `completed` Issue Type and `failed` native Priority.

For an independent native-field operation:

- `pending`: not yet attempted or safely resumable.
- `completed`: the live GitHub state proves this operation succeeded.
- `failed`: the operation did not complete or returned an API/runtime failure.
- `conflict`: completion cannot be proved safely, or a live value differs from the intended YAML value and retry could overwrite manual intent.

Issue Type and native Priority resume only after live-state checks prove that the operation is incomplete and the retry is safe. A later manual GitHub value change does not cause a completed operation to be retried or silently corrected.

The block parser updates only text between the delimiters. It rejects missing, malformed, duplicate, or ambiguous blocks as metadata conflicts.

## ImportPlanItem

| Property | Type | Rules |
|---|---|---|
| `Item` | BacklogItem | Source item. |
| `Classification` | enum | `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, or `INVALID`. |
| `ExistingIssue` | GitHubIssue? | Exact marker match, if discovered. |
| `Operations` | operation collection | Creation/native fields/membership/status/relationship state. |
| `FailureCause` | string? | Present for failed/skipped/conflict/invalid items. |

## GitHubIssue

| Property | Type | Rules |
|---|---|---|
| `NodeId` | string | GraphQL node identity. |
| `DatabaseId` / `RestIssueId` | integer | Numeric REST Issue database ID. |
| `Number` | integer | REST Issue number. |
| `Title` | string | Existing title; never overwritten by this tool. |
| `Body` | string? | Existing body; only the importer metadata block may change. |
| `IssueTypeId` | string? | Existing native Issue Type. |
| `IssueFieldValues` | map | Existing native field values. |

## GitHubEnvironment

| Property | Type | Rules |
|---|---|---|
| `RepositoryId` | string | Existing repository node ID. |
| `ProjectId` | string | Existing Certus Project node ID. |
| `StatusFieldId` | string | Project Status field node ID. |
| `StatusOptions` | map | Required exact option names/IDs. |
| `IssueTypeIds` | map | Enabled Epic/Feature IDs. |
| `NativePriorityFieldId` | string | Native Priority field ID. |
| `NativePriorityOptions` | map | Urgent/High/Medium/Low option names/IDs. |

## Persistence Invariants

- Marker identity is never inferred from title or YAML fields.
- A stable ID may map to exactly one Issue.
- Issue-number mapping changes only after confirmed creation.
- Completed metadata operations are not repeated.
- The `issue_type` and `native_priority` metadata operations are tracked and resumed independently.
- Parent relationship operations use the parent Issue number for the REST path and the child's numeric `DatabaseId` for `sub_issue_id`.
- Pending operations require live-state proof before retry.
- Metadata updates preserve all body text outside the importer block.
- Parent Epic availability alone controls dependent Feature skip behavior.
- Dependencies are validation-only and body content only.
