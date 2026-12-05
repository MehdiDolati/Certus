# Implementation Plan: GitHub Backlog Importer

**Branch**: `004-backlog-importer` | **Date**: 2026-12-05 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/004-backlog-importer/spec.md`

## Summary

Create a standalone .NET 10 console importer that validates and previews the approved YAML backlog, then applies it to the Certus repository and Project only after explicit interactive confirmation. Discovery uses exact immutable-ID markers. Writes run Epic-first, with Issue-number and importer-owned body metadata persisted immediately for safe reruns. The tool uses YamlDotNet and authenticated GitHub REST/GraphQL operations, with no database or runtime-Certus integration.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`)

**Primary Dependencies**: YamlDotNet; GitHub CLI `gh` for authenticated REST/GraphQL calls; xUnit, FluentAssertions, and Moq for tests.

**Storage**: `docs/backlog/certus-backlog.yaml` remains the append-only import definition. Only `github.issue_number` may be updated in YAML. Importer-owned delimited metadata is stored in Issue bodies.

**Testing**: xUnit with mocked GitHub/YAML boundaries. Cover structural validation, discovery, conflicts, ordering, recovery metadata, field/Project operations, and reporting.

**Target Platform**: Maintainer workstation on Windows or another platform supported by .NET 10.

**Project Type**: Standalone console application under `tools/Certus.BacklogImporter`.

**Performance Goals**: Complete the approved backlog with bounded API calls and per-item progress; no separate latency or throughput target is specified.

**Constraints**: Preview and structural validation cannot write. Apply requires interactive confirmation. No database or elaborate logging. Never synchronize or overwrite manual Issue titles/descriptions/fields. Ordinary dependencies remain body metadata and do not affect ordering. Epic-to-Feature relationships use Sub-issues.

**Scale/Scope**: All items in the approved YAML file for `MehdiDolati/Certus` and the existing `Certus` Project.

## Constitution Check

| Principle / constraint | Check |
|---|---|
| I. Spec-driven development | PASS - the approved specification contains requirements, acceptance criteria, test mapping, edge cases, and measurable outcomes. |
| II. Clean Architecture | PASS - the standalone tool is outside the runtime bounded contexts and creates no reverse runtime dependency. |
| III. Research before trading | PASS - no trading or strategy behavior is introduced. |
| IV. Test-first and coverage gates | PASS - importer tests must be written from acceptance criteria before implementation. |
| V. Progressive autonomy and transparency | PASS - apply is human-confirmed; preview is non-mutating; conflicts require manual resolution. |
| Append-only YAML | PASS - only Issue-number mappings may be persisted back into YAML. |

**Post-design gate**: PASS, subject to native Issue Field scope and API availability in the maintainer environment.

## Validation Strategy

- Test complete-YAML structural validation and item-level invalidation before any write.
- Test exact marker discovery, mapped-Issue marker mismatches, duplicate markers, title-only mismatches, and removed/ambiguous mappings.
- Test no-op preview, apply confirmation rejection, Epic-before-Feature ordering, ordinary-dependency semantics, and parent-based Feature skipping.
- Test Issue-number persistence immediately after creation and recovery metadata updates after each completed operation.
- Test Issue-number scalar replacement preserves unrelated YAML content and comments, and fails safely for unsupported YAML representations.
- Test missing/malformed metadata as conflicts, completed operations as non-repeatable, safe pending resumes, and manual-content preservation.
- Test `issue_type` and `native_priority` independently for completed, failed, resumed, and conflict outcomes.
- Test Sub-issues use the parent's Issue number in the REST path and the child's numeric REST database ID in `sub_issue_id`.
- Test repository/Project field discovery, Issue Type, native Priority field values, Project Status options, permissions, and Sub-issues preflight.
- Test Sub-issues path and payload identifiers: parent Issue number plus child REST database ID.
- Test independent failures and terminal counts/links for every classification.

## Project Structure

### Documentation (this feature)

```text
specs/004-backlog-importer/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── importer-cli.md
└── tasks.md
```

`tasks.md` is created only by `/speckit-tasks`.

### Source Code (repository root)

```text
tools/
└── Certus.BacklogImporter/
    ├── Program.cs
    ├── Certus.BacklogImporter.csproj
    ├── Models/
    ├── Parsing/
    ├── Validation/
    ├── Discovery/
    ├── GitHub/
    ├── Import/
    ├── Reporting/
    └── YAML/

tests/
└── Certus.BacklogImporter.Tests/
    ├── Validation/
    ├── Discovery/
    ├── Import/
    ├── GitHub/
    └── Reporting/
```

**Structure Decision**: Add one standalone console project and one xUnit test project. Keep the Certus runtime solution projects unchanged. Introduce interfaces around YAML persistence and GitHub operations so validation, preview, recovery, API failures, and reporting can be tested deterministically.

## Complexity Tracking

No constitutional violations require justification. A separate standalone project is explicitly recommended by the approved specification and keeps mutating GitHub administration outside the Certus runtime application.
