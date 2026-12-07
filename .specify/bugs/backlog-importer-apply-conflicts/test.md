# Bug Verification: Backlog Importer Apply conflicts

- **Slug**: backlog-importer-apply-conflicts
- **Tested**: 2026-12-07
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: partial

## Summary

The offline reproduction passed: the reported read-only scope set stopped Apply before confirmation, and simulated Priority and Project operations used the corrected request and recovery paths. All importer tests passed. The original GitHub-backed Apply was not rerun, so live recovery remains unverified.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (offline equivalent) | Scenario command below, with injected GitHub responses | pass | Exit 0; 17 passed. With the reported scopes, Apply returned `3` without prompting or writing. The wire test verified numeric `field_id` and option-name `value` under `issue_field_values`. Recovery used the selected Project and Issue IDs, blocked children of both kinds of failed Epic, and resumed a partial import without duplicating the Issue or rewriting its saved mapping. |
| Reproduction (live Apply) | GitHub-backed command in the assessment | skipped | It can write Issues, Project items and YAML mappings. No live run or credential changes were authorized. |
| New / updated tests | Focused command below | pass | Exit 0; 87 passed, 0 failed, 0 skipped. |
| Regression suite | `dotnet test tests/Certus.BacklogImporter.Tests/ --no-build --no-restore` | pass | Exit 0; 168 passed, 0 failed, 0 skipped. |
| Lint / type-check | `dotnet build tools/Certus.BacklogImporter/ --configuration Release --no-restore`; `git -c core.safecrlf=false diff --check` | pass | Both exited 0. Release build had 0 warnings and 0 errors. |
| Saved mapping integrity | `git diff --exit-code HEAD -- docs/backlog/certus-backlog-test.yaml`; count issue numbers in the fixture | pass | Exit 0. The backlog matches `HEAD`, with 21 populated and 11 null mappings. |

Scenario and focused commands:

```bash
dotnet test tests/Certus.BacklogImporter.Tests/ --no-build --no-restore \
  --filter 'FullyQualifiedName~Apply_ReportedScopesWithRepositoryAndProjectEditAccess|FullyQualifiedName~SetPriority_DiscoveredOption|FullyQualifiedName~GetLiveIssueStateAsync_PriorityPages|FullyQualifiedName~ReadIssueProjectStateAsync_ItemOnLaterPage|FullyQualifiedName~ApplyAsync_ThrownAndReturnedEpicConflicts|FullyQualifiedName~ApplyAsync_ProjectAddFailsAfterCreationAndSave|FullyQualifiedName~ApplyAsync_StatusWriteFailsForExistingMember' \
  --logger 'console;verbosity=normal'

dotnet test tests/Certus.BacklogImporter.Tests/ --no-restore \
  --filter 'FullyQualifiedName~RecoveryReadTests|FullyQualifiedName~ImportOrchestratorTests|FullyQualifiedName~ApplyGateTests|FullyQualifiedName~GitHubMutationClientTests|FullyQualifiedName~PreflightTests|FullyQualifiedName~ReadContractTests|FullyQualifiedName~ReadClientTests'
```

## Output Excerpts

```text
Test Run Successful.
Total tests: 17
     Passed: 17
Passed!  - Failed:     0, Passed:    87, Skipped:     0, Total:    87
Passed!  - Failed:     0, Passed:   168, Skipped:     0, Total:   168
Build succeeded. 0 Warning(s), 0 Error(s)
Populated Issue-number mappings: 21
Null Issue-number mappings: 11
```

## Residual Risks

- The fixtures validate request shape, permission decisions, and recovery behavior; they do not prove the live endpoint accepts the request for the target repository, or that the effective credential can write to the selected Project.
- The 21 saved mappings were checked locally but not reconciled with remote Issue markers, operation metadata, or Project state.

## Recommendation

Keep verification partial until a separately authorized end-to-end check. First reconcile the 21 existing mappings against their exact Issue markers and verify the effective credential's Project write access. Then confirm that the plan will reuse mapped Issues before authorizing a live Apply.
