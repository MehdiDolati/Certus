# Bug Verification: YAML Issue-number persistence for prefixed item IDs

- **Slug**: yaml-issue-number-persistence
- **Tested**: 2026-12-07
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: partial

## Summary

The YAML persistence failure did not reproduce on a disposable copy of the supplied backlog: all 32 mappings were updated without changing unrelated text. The importer tests, including exact-marker recovery with mocked GitHub clients, all passed. The original live Apply was not rerun.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (local YAML portion) | `dotnet fsi --nologo --quiet --readline-` — loaded the Release writer and parser, then wrote unique synthetic Issue numbers to a copy of `docs/backlog/certus-backlog-test.yaml` | pass | Exit 0. Reparsed after each write to check that only the intended mapping changed, including `E1` / `E1.1` and `E13` / `E13.1`. Compared the full UTF-8 text after reversing the value edits. The original file was unchanged. |
| Reproduction (live Apply) | GitHub-backed `apply` from the assessment, steps 2–3 | skipped | The command can create or change live Issues and Project entries. No GitHub calls were made. |
| New / updated tests | `dotnet test tests/Certus.BacklogImporter.Tests/ --no-restore --filter 'FullyQualifiedName~YamlPersistenceTests\|FullyQualifiedName~ImportOrchestratorTests'` | pass | Exit 0; 15 passed. Covers prefix-safe writes, marker-based recovery without duplicates, and persistence conflicts that skip dependent Features. |
| Regression suite | `dotnet test tests/Certus.BacklogImporter.Tests/ --no-build --no-restore` | pass | Exit 0; 106 passed, 0 failed, 0 skipped. |
| Lint / type-check | `dotnet build tools/Certus.BacklogImporter/ --configuration Release --no-restore`; `git diff --check` | pass | Both exited 0. Release build reported 0 warnings and 0 errors. No whitespace errors. |

## Output Excerpts

```text
PASS: 32 fixture mappings updated, including E1/E1.1 and E13/E13.1. Only scalar values changed; original file unchanged.
Passed!  - Failed:     0, Passed:    15, Skipped:     0, Total:    15
Passed!  - Failed:     0, Passed:   106, Skipped:     0, Total:   106
Build succeeded. 0 Warning(s), 0 Error(s)
```

## Residual Risks

- The 14 Epic Issues reported from the earlier run were not inspected. Live exact-marker discovery and end-to-end recovery on the target repository and Project remain unverified.

## Recommendation

Keep the result partial until an explicitly authorized end-to-end check. Before any live Apply, review the existing Epic markers and YAML mappings, then confirm the plan would resume the existing Epics rather than create duplicates.
