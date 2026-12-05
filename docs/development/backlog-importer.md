# Certus Backlog Importer

**Status:** Approved for implementation — not yet implemented
**Scope:** Initial, append-only transfer of the approved Epic and Feature backlog into the existing Certus GitHub repository and Project

This document records the approved Backlog Importer contract. The broader
work-item and Spec Kit workflow is described in the
[management model](management-model.md).

## 1. Purpose and Boundaries

The Backlog Importer is a small standalone C#/.NET 10 console tool, proposed at
`tools/Certus.BacklogImporter`. It reads
[`docs/backlog/certus-backlog.yaml`](../backlog/certus-backlog.yaml) and imports
Epics and Features into the existing Certus GitHub repository and Project.

The importer is not part of the Dashboard or trading-domain runtime. GitHub
becomes authoritative for imported items after a successful import. The YAML
file is an approved interchange/import definition for the initial transfer,
not a continuous or two-way synchronization source.

## 2. CLI and Safety

The command surface is:

```text
certus backlog import --preview
certus backlog import --apply
```

Preview reads the YAML and GitHub state and displays the planned operations. It
does not write to GitHub or the YAML file.

Apply performs the same planning and displays the plan before requiring
explicit interactive human confirmation. The initial version must not provide
a non-interactive confirmation bypass.

## 3. Identity and Idempotency

Every imported Issue has a stable identity marker in its body:

```text
<!-- certus-backlog-id: E1.1 -->
```

The YAML item ID is immutable after import. Discovery follows these rules:

1. If `github.issue_number` is populated, retrieve that Issue and validate that
   its body contains the exact marker for the YAML ID.
2. Otherwise, search the repository's Issues for the exact marker.
3. Exactly one marker match is reused.
4. No match means the Issue may be created.
5. Multiple matches are a conflict; do not select one arbitrarily.
6. Title similarity is never an identity match.

A mapped Issue with a missing or mismatched marker is a conflict requiring
human review.

## 4. Importer-Owned Operation Metadata

Each imported Issue has a separate, clearly delimited importer-owned metadata
block in its body. The stable identity marker is separate from this block.
The metadata records its schema version and whether Issue creation, Issue field
configuration, Project membership, Project Status, and the parent relationship
have completed. The parent relationship is not applicable when the Feature has
no parent.

The metadata distinguishes completed operations from pending operations.
Completed operations must not be repeated merely because a user later changes
or clears a GitHub field. Incomplete operations may be resumed. Missing or
malformed metadata on an existing imported Issue is a conflict requiring
human review.

The importer must never replace user-authored Issue content. When recording
operation progress, it updates only its own bounded metadata block and
preserves the rest of the Issue body. Persist the metadata after each
successful operation where technically possible. Do not introduce a separate
database or elaborate logging infrastructure.

The following illustrates the required metadata semantics; exact serialization
and parser details are implementation details to verify:

```text
<!-- certus-backlog-importer-metadata:start
schema_version: 1
issue_creation: complete
field_configuration: pending
project_membership: pending
project_status: pending
parent_relationship: not_applicable
certus-backlog-importer-metadata:end -->
```

`parent_relationship` is `pending` when a parent is required and not yet
established, and `complete` after the official relationship is confirmed.
`issue_creation` is complete on an Issue that has been created. The
`field_configuration` state covers the native Issue Type and native Issue
Priority; `project_status` tracks the Project Status operation separately.

## 5. Import Order and Recovery

Apply processes operations in this order:

1. Validate the YAML.
2. Discover existing Issues and validate their identity and metadata.
3. Create missing Epics.
4. Create Features after their parent Epic exists, when they have a parent.
5. Set native Issue Type and native Issue Priority.
6. Add each Issue to the existing Certus Project.
7. Set the configured Project Status.
8. Establish official GitHub Sub-issues relationships.
9. Persist each successfully created Issue number immediately in the YAML.
10. Report all results.

A Feature with `parent: null` is allowed and does not require a parent
relationship. A failed independent item must not prevent unrelated valid items
from being processed. If a parent Epic fails, skip its dependent Features. Do
not delete successfully created Issues when a later operation fails.

Subsequent executions may resume operations recorded as pending when the
operation is demonstrably incomplete and retrying it is safe. Inspect the
current GitHub state before retrying. GitHub operations and metadata updates
are separate writes, so if the importer cannot reliably establish whether a
pending operation previously succeeded, and retrying it could overwrite an
intentional manual change, report `CONFLICT` and require human review instead
of automatically repeating the operation. The importer cannot guarantee
exactly-once execution or perfect recovery across separate writes.

## 6. GitHub Mapping

| YAML field | GitHub destination |
|---|---|
| `id` | Stable identity marker in the Issue body |
| `title` | Issue title |
| `description` | Main Issue body |
| `type` | Native GitHub Issue Type |
| `priority` | Native GitHub Issue Priority |
| `status` | Certus Project Status |
| `parent` | Official GitHub Sub-issues relationship |
| `dependencies` | Preserved in the Issue body |
| `scope` | Preserved in the Issue body |
| `source` | Preserved in a Sources section in the Issue body |
| `github.issue_number` | GitHub Issue number mapping |

A null `priority` means do not set Priority. Native Issue Priority is distinct
from the separate Project Priority field. All imported Issues must be added to
the existing Certus Project.

## 7. Existing Issues, Manual Changes, and Append-Only Behavior

- Never overwrite manual GitHub changes.
- Never update an existing Issue title or user-authored description from YAML.
- Complete only operations recorded as pending in importer metadata.
- Report mismatches rather than silently correcting them.
- An Issue with a similar title but no exact identity marker is not a match.
- New YAML IDs may be imported.
- Removing an existing YAML ID must not delete or archive its GitHub Issue.
- Changing an existing YAML item must not update its GitHub Issue; report
  detected differences.
- Re-running the importer must not create duplicates.

Changing an imported ID is not supported: IDs are stable identity, not editable
titles. An Issue left behind after its YAML item is removed remains in GitHub.

## 8. Validation

Validate the complete YAML structure before any GitHub write:

- Supported `schema_version`.
- Unique, non-empty item IDs.
- Supported item types: `Epic` and `Feature`.
- Required, non-empty titles and descriptions.
- Priority is a supported value or `null`.
- Status is a valid option in the existing Certus Project.
- Scope is a supported value.
- Parent references resolve to valid Epics; a Feature may have a null parent.
- Dependency references resolve to existing items.
- No self-dependencies or dependency cycles.
- `github.issue_number` is valid or `null`.

The documented Priority values are `Urgent`, `High`, `Medium`, and `Low`.
Supported scopes are `mandatory-release-1`,
`high-priority-non-gating`, and `later-release`. The currently configured
Project Status spelling is `Canceled` (one “l”), alongside `Backlog`, `Ready`,
`In Progress`, `In Review`, and `Done`. Validate configured field options
before applying changes; the importer must not change Project settings.

Structural errors stop the entire operation before any GitHub write. An
item-level error invalidates that item and dependent Features; independent
valid items may still be processed.

## 9. Reporting

Report each item using one of these statuses:

- `CREATE`
- `ALREADY_IMPORTED`
- `RESUME`
- `CONFLICT`
- `INVALID`

The terminal report includes counts, causes of failures, and links to created
Issues. Do not introduce a separate logging or reporting infrastructure in the
initial version.

## 10. Technical Direction and Verification

### Confirmed repository facts

- The application and solution target .NET 10. Existing tests use xUnit and
  Moq.
- No backlog-importer CLI, YAML parser reference, or GitHub API client was
  found in the repository.
- The backlog file currently uses schema version 1 and contains Epic and
  Feature items with stable IDs and `github.issue_number` mappings.
- Native `Epic` and `Feature` Issue Types are already in use.
- The existing Certus Project has a Project Status option named `Canceled`
  and a separate Project Priority field. Project Priority is not native Issue
  Priority.
- The existing GitHub integration in the Spec Kit extension handles
  task-to-issue workflows; it is not this importer.

### Approved implementation recommendation

- Use a standalone .NET 10 console application at
  `tools/Certus.BacklogImporter`.
- Use YamlDotNet for YAML parsing and ordinary C# validation for the stated
  rules.
- Use GitHub CLI authentication and `gh api` where needed. Use REST or
  GraphQL only for operations not covered by the CLI.
- Use xUnit and mocked GitHub interactions. Ordinary tests must not create
  real GitHub Issues.
- Avoid an unnecessary synchronization framework, database, or generic CLI
  framework.

### Details to verify before or during implementation

- Resolve the native Priority Issue Field ID and option; do not use the
  separate Project Priority field.
- Verify the authenticated user's permissions for Issue creation, Issue
  fields, Project item/status changes, and Sub-issues.
- Verify how the selected GitHub API operations expose and update operation
  metadata while preserving body content.
- Exercise the failure window between a successful GitHub operation and its
  metadata update, and prove that retry logic does not overwrite manual values.
- Confirm safe, immediate YAML number persistence without losing unrelated
  YAML content.
- The current build workflow installs .NET 9.0.x although application projects
  target .NET 10; verify the CI SDK before adding the tool to the build.

The importer is approved for implementation, but none of these implementation
details imply that the tool or its tests already exist.
