# Bug Fix: YAML Issue-number persistence for prefixed item IDs

- **Slug**: yaml-issue-number-persistence
- **Fixed**: 2026-12-07
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

The writer now replaces only the parsed `github.issue_number` scalar for the exact item ID. On a rerun, Apply saves a null mapping for an Issue rediscovered by its exact stable marker before resuming; if the save fails, Apply reports a conflict with the known Issue number and link and skips dependent Features.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tools/Certus.BacklogImporter/YAML/BacklogWriter.cs` | Modified | Uses YamlDotNet source marks instead of a substring scan. Preserves quotes, comments, encoding, and line endings. Retains temporary-file replacement and rollback. |
| `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs` | Modified | Shares the YAML persistence checkpoint between new Issues and exact-marker recovery. Does not rewrite populated mappings. |
| `tests/Certus.BacklogImporter.Tests/Import/YamlPersistenceTests.cs` | Modified | Adds whole-file preservation checks and verifies that ambiguous or unsupported inputs are not changed. |
| `tests/Certus.BacklogImporter.Tests/Import/ImportOrchestratorTests.cs` | Added | Tests recovery order, no duplicate creation, populated mapping preservation, and persistence conflicts. |

## Tests Added or Updated

- `YamlPersistenceTests::ReplaceIssueNumber_PlainBlockScalar_Should_PreserveOtherText` — compares the complete output for a single plain scalar.
- `YamlPersistenceTests::ReplaceIssueNumber_PrefixedIds_Should_ChangeOnlyExactMapping` — covers `E1`/`E1.1`/`E1.2` and `E13`/`E13.1`, preserving sibling values, unrelated keys, quotes, comments, mixed line endings, and the UTF-8 BOM where present.
- `YamlPersistenceTests::ReplaceIssueNumber_UnsupportedOrAmbiguousScalar_Should_LeaveFileUnchanged` — verifies rejection of aliases, duplicates, empty spans, flow-style mappings, and multiline values without changing the file.
- `ImportOrchestratorTests::ApplyAsync_MarkerMatchWithoutMapping_Should_PersistBeforeResuming` — verifies a null mapping is written before Issue updates and no duplicate is created.
- `ImportOrchestratorTests::ApplyAsync_ValidatedExistingMapping_Should_NotRewriteMapping` — verifies a populated mapping is left alone.
- `ImportOrchestratorTests::ApplyAsync_RecoveryPersistenceFails_Should_ReportKnownIssueAndSkipChild` — verifies the conflict retains the Issue number and link, no GitHub writes occur, and the child is skipped.

## Local Verification

- `dotnet test tests/Certus.BacklogImporter.Tests/ --no-restore --filter 'FullyQualifiedName~YamlPersistenceTests|FullyQualifiedName~ImportOrchestratorTests'` → before the fix, 9 failed and 6 passed; observed the reported `must contain exactly one issue_number line` error and missing recovery persistence. After the fix, all 15 passed.
- `dotnet test tests/Certus.BacklogImporter.Tests/ --no-restore` → 106 passed, 0 failed, 0 skipped.
- `git diff --check` → no whitespace errors.
- Manual checks: Reviewed the patch. No live GitHub commands were run, and `docs/backlog/certus-backlog-test.yaml` was not changed.

## Deviations from Assessment

None.

## Follow-ups

- Run `$speckit-bug-test slug=yaml-issue-number-persistence` for formal verification.
- Review the stable markers and YAML mappings from the reported partial run before any confirmed Apply against the live target.
