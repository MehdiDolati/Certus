# Contract: Backlog Importer CLI

**Feature**: [spec.md](../spec.md)

This is an external operational contract for maintainers. It is not a public HTTP API.

## Commands

```text
Certus.BacklogImporter preview [--backlog <path>] [--repository MehdiDolati/Certus] [--project Certus]
Certus.BacklogImporter apply [--backlog <path>] [--repository MehdiDolati/Certus] [--project Certus]
```

Defaults:

- Backlog: `docs/backlog/certus-backlog.yaml`
- Repository: `MehdiDolati/Certus`
- Project: `Certus`

## Preview

Exit code `0`:

- A complete plan was produced.
- Item-level validation errors are included in the plan as `INVALID` items; they do not abort Preview or change a successful process exit.
- Structural validation passed.
- No GitHub mutation occurred.
- No YAML mutation occurred.

Exit code `2`:

- Complete structural validation failed.
- No GitHub mutation occurred.
- Item-level validation failures are not process-level structural failures and are therefore not Exit Code 2 results.

Exit code `3`:

- GitHub discovery/preflight/read failure.
- No mutation occurred.

## Apply

Exit code `0`:

- Preflight succeeded.
- Interactive confirmation was affirmative.
- Processing completed; the terminal report is authoritative. Individual runtime failures are reported as item results rather than a process-level validation failure.

Exit code `1`:

- Affirmative confirmation was not received.
- No mutation occurred.

Exit code `2`:

- Complete structural validation failed.
- Apply stops before its first mutation.
- No GitHub or YAML mutation occurred.
- Item-level validation errors are `INVALID` per-item results, not structural validation failures. Apply continues with unrelated valid items rather than aborting for those results.

Exit code `3`:

- Apply preflight failed before the first GitHub write.
- No mutation occurred.

Exit code `4`:

- GitHub runtime/read/write infrastructure failed in a way that prevented a result; partial state, when possible, is described in the terminal report.

## Confirmation

Apply must accept no `--yes`, environment, or piped non-interactive bypass. It prompts with a complete plan summary and requires a documented affirmative response. EOF or an unmatched response rejects Apply.

## Per-Item Result

Every item is emitted with exactly one classification:

```text
CREATE
ALREADY_IMPORTED
RESUME
SKIPPED
CONFLICT
INVALID
```

Each result includes stable item ID and, when relevant, Issue number/link and an exact failure or skip cause.

## Terminal Report

The report contains counts for all six classifications, successful Issue links, item failures/skips, and confirmation/preflight outcome.
