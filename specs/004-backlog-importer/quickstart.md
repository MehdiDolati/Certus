# Quickstart: GitHub Backlog Importer

**Feature**: [spec.md](./spec.md)
**Plan**: [plan.md](./plan.md)

## Prerequisites

- .NET 10 SDK.
- GitHub CLI `gh` 2.x authenticated to `github.com`.
- Access to `MehdiDolati/Certus` and the existing `Certus` Project.
- Repository `Issues: write` for Issue creation, native Issue Type updates, body metadata updates, and setting native Issue Field values.
- Owner-native Issue Field listing permission `Issue Fields: read` for fine-grained tokens.
- Project read/write permissions for discovering and mutating Project membership and Status.
- For classic PAT authentication: `read:user` when listing owner-native issue fields, repository push access for setting issue-field values, and `read:project`/`project` scopes as required for Project reads/writes.
- For fine-grained tokens, keep owner-native Issue Field listing separate from repository operations: `Issue Fields: read` for listing; `Issues: write` for setting repository Issue Field values; Projects read/write for Project operations. Repository Issues permissions alone are not sufficient to list owner-native Issue Fields.
- Repository administrator access is not required when the minimum operation permissions above are sufficient.
- GitHub native Issue Types `Epic` and `Feature`, native Priority field, and Project Status options.

## Build and Test

```bash
dotnet restore
dotnet build tools/Certus.BacklogImporter/Certus.BacklogImporter.csproj
dotnet test tests/Certus.BacklogImporter.Tests/
```

## Preview

From the Certus repository root:

```bash
dotnet run --project tools/Certus.BacklogImporter -- preview
```

Preview validates the complete YAML, reads GitHub discovery state and configuration, and prints every item's planned classification. It must perform no GitHub mutation and no YAML write.

## Apply

```bash
dotnet run --project tools/Certus.BacklogImporter -- apply
```

The command performs preflight, prints the plan, and prompts for explicit interactive confirmation. Answering anything other than the documented affirmative confirmation aborts without writes.

## Validation Scenarios

1. Run preview with `docs/backlog/certus-backlog.yaml` unchanged; verify zero GitHub/YAML changes.
2. Use a temporary YAML copy to test structural and item-level validation separately: verify a complete structural error stops the entire operation before writes; verify an item-level error classifies only that item `INVALID` while unrelated valid items remain processable, and verify required parent failures yield `SKIPPED` Features while ordinary dependency failures do not.
3. Run apply and reject confirmation; verify zero writes.
4. Run apply affirmatively; verify Epics precede Features and parent relationships are established.
5. Repeat apply; verify exact marker matches reuse Issues and no duplicates are created.
6. Change an existing Issue title/body manually; rerun; verify no silent correction.
7. Interrupt an apply after Issue creation; rerun; verify the number mapping and incomplete operation metadata produce only safe resumes.
8. Remove classic PAT scopes or fine-grained Issue/Project/native-field permissions; verify preflight stops before writes and the report distinguishes the missing permission type.
9. Introduce duplicate exact markers; verify the affected item is `CONFLICT`.
10. Fail an ordinary dependency while retaining a valid parent Epic; verify the item remains eligible.

## Expected Terminal Report

The report includes counts for `CREATE`, `ALREADY_IMPORTED`, `RESUME`, `SKIPPED`, `CONFLICT`, and `INVALID`, item failure/skip causes, and links for successfully created Issues.
