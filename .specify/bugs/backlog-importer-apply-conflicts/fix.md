# Bug Fix: Backlog Importer Apply handles Priority, preflight, and recovery conflicts

- **Slug**: backlog-importer-apply-conflicts
- **Fixed**: 2026-12-07
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Apply now uses GitHub's native Priority contract, blocks a known missing Project write grant before confirmation, and checks recovery against the selected Project and Issue. Runtime conflicts retain the failing operation, known Issue link, and any completed creation or YAML write; both thrown and returned Epic conflicts block their dependent Features.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tools/Certus.BacklogImporter/GitHub/GitHubMutationClient.cs`, `IGitHubMutationClient.cs`, `NativeFieldOperations.cs` | Modified | Keep Priority `POST`, sending a numeric `field_id` and the discovered option name in `issue_field_values`, using the native field discovery API version. Reject incomplete or error-bearing Project mutation responses before checkpointing. |
| `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs`, `IGitHubReadClient.cs`, `Models/GitHubReadModels.cs` | Modified | Read Project grant and role evidence through the same `gh` context, and parse complete paged Priority results by field ID. Read Project membership and Status by the selected Project and Issue node IDs, keeping archived and unreadable results distinct from absence. |
| `tools/Certus.BacklogImporter/GitHub/Preflight.cs`, `Import/ApplyCommand.cs`, `Import/PreviewCommand.cs` | Modified | Stop with exit `3` on a known denial or failed required read. Report unobservable evidence as unverified. Share read-only plan construction, then pass the checked environment to Apply only after confirmation. |
| `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`, `Models/BacklogModels.cs`, `Reporting/ImportReport.cs` | Modified | Checkpoint membership independently of Status. Reuse a confirmed Project item ID, and retry existing Status writes only when live state proves the field is unset. Finalize each item once for reporting and parent gating; keep successful creation and YAML persistence visible even when a later step fails. |
| `tests/Certus.BacklogImporter.Tests/GitHub/`, `tests/Certus.BacklogImporter.Tests/Import/` | Added / modified | Offline wire-format, permission-gate, selected-Project, and partial-import regressions. |

## Tests Added or Updated

- `GitHubMutationClientTests::SetPriority_DiscoveredOption_Should_PostVersionedNumericFieldIdAndOptionName` — captures `gh` arguments and body. Related tests reject invalid IDs, blank names, and incomplete Project mutation results.
- `RecoveryReadTests::GetLiveIssueStateAsync_PriorityPages_Should_RequireCompleteDocumentedResponse` — covers populated and absent values, later pages, and incompatible responses. The Project cases cover the selected IDs, later pages, archived items, partial errors, and uncertain Status values.
- `ApplyGateTests::Apply_ReportedScopesWithRepositoryAndProjectEditAccess_Should_StopBeforePrompt` — uses the reported granted scopes with otherwise-valid reads and asserts exit `3`, no prompt, and no writes. Controls cover a sufficient scope, explicit role denial, failed checks, unknown grants, and read-only Preview.
- `ReadClientTests::GetAuthenticatedIdentityAsync_AcceptedScopesHeader_Should_NotCountAsGranted` — distinguishes granted scopes from accepted scopes. Owner checks cover personal and organization Projects.
- `ImportOrchestratorTests::ApplyAsync_ThrownAndReturnedEpicConflicts_Should_KeepKnownIssuesAndSkipOnlyTheirChildren` — covers consistent parent gating and unrelated progress.
- `ImportOrchestratorTests::ApplyAsync_ProjectAddFailsAfterCreationAndSave_Should_ReportSideEffectsAndResumeWithoutDuplication` and `ApplyAsync_StatusWriteFailsForExistingMember_Should_CheckpointAndRetryOnlyProvenUnsetStatus` — cover partial writes and a safe rerun without duplicate creation or re-adding an existing member.

## Local Verification

- `dotnet test tests/Certus.BacklogImporter.Tests/ --no-restore` → **168 passed**, 0 failed, 0 skipped.
- `dotnet test tests/Certus.BacklogImporter.Tests/ --no-build --no-restore --filter 'FullyQualifiedName~RecoveryReadTests|FullyQualifiedName~ImportOrchestratorTests|FullyQualifiedName~ApplyGateTests|FullyQualifiedName~GitHubMutationClientTests|FullyQualifiedName~PreflightTests|FullyQualifiedName~ReadContractTests|FullyQualifiedName~ReadClientTests'` → **87 passed**, 0 failed.
- `dotnet build tools/Certus.BacklogImporter/ --configuration Release --no-restore` → succeeded with 0 warnings and 0 errors.
- `git diff --check` and `git diff --exit-code -- docs/backlog/certus-backlog-test.yaml` → passed. The fixture hash matches `HEAD`, preserving all 21 saved mappings.
- The test execution was offline, with injected GitHub responses. No live Apply, credential changes, or production YAML writes were performed. No pre-change red run was recorded for the new transport tests; the injected runner and interface changes were needed to exercise them without contacting GitHub.

## Deviations from Assessment

No change to the preferred remediation. Supporting scope includes the shared plan builder in `PreviewCommand.cs`, the native Priority helper call site, and the read/report models. The live Issue reader also distinguishes an explicit null Issue Type from missing or malformed evidence so the recovery path does not mistake a failed read for an unset type.

## Follow-ups

- Run `$speckit-bug-test slug=backlog-importer-apply-conflicts` for formal verification.
- Before a separately authorized live Apply, reconcile the saved mappings with the exact stable markers and confirm the effective credential has Project write access. This fix does not grant permissions or change the existing Issues.
