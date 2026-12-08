# Bug Assessment: Apply blocks a credential without Project write scope

- **Slug**: backlog-importer-project-scope
- **Created**: 2026-12-07
- **Source**: Pasted PowerShell transcript; code inspected at `e172178`
- **Verdict**: invalid — expected preflight rejection, not an importer defect
- **Severity**: low — Apply is blocked until the correct credential is selected or authorized; preflight stops before writes.

## Report (verbatim or summarized)

```text
PS D:\Certus> dotnet run --project .\tools\Certus.BacklogImporter -- apply --backlog .\docs\backlog\certus-backlog-test.yaml --repository MehdiDolati/backlog-importer-test --project "Backlog Importer Test"
Project write scope is unavailable. X-OAuth-Scopes: The effective GitHub credential is missing the required 'project' scope; 'read:project' only permits queries.
Preflight failed. No mutations occurred.
```

## Symptom

Apply stops before prompting because the active GitHub credential has an observable classic OAuth scope list that does not contain `project`. This is the early rejection introduced by the [Apply conflicts fix](../backlog-importer-apply-conflicts/fix.md); previously the same missing permission surfaced only after Apply had begun making changes. This output does not exercise the downstream Priority or Project recovery paths.

## Reproduction

1. Use the reported repository and Project with otherwise-valid reads and a classic credential whose granted scopes include `read:project` but not `project`.
2. Run the reported Apply command. The expected result is the cited scope diagnostic and exit `3`, before confirmation, Issue or Project writes, or YAML updates.
3. Reproduced offline with the existing fake GitHub transport. The reported missing-scope case and four confirmation controls all passed (`dotnet test tests/Certus.BacklogImporter.Tests/ --no-build --no-restore --filter 'FullyQualifiedName~Apply_ReportedScopesWithRepositoryAndProjectEditAccess|FullyQualifiedName~Apply_AllowedOrUnobservableGrants'`). The live command was not rerun.

## Suspected Code Paths

- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:46` — reads the granted `X-OAuth-Scopes` header from the effective `gh` identity request, not the accepted-scope header.
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:876` — requires the exact `project` scope in an observed classic list; `read:project` does not satisfy it.
- `tools/Certus.BacklogImporter/GitHub/Preflight.cs:79` and `tools/Certus.BacklogImporter/Import/ApplyCommand.cs:72` — reject the known denial before the confirmation prompt at line 90. `ApplyCommand.cs:110` reports no mutations and returns `3`.
- `tests/Certus.BacklogImporter.Tests/Import/ApplyGateTests.cs:20` — asserts that missing `project` blocks Apply even when the repository and Project role otherwise allow editing.
- `specs/004-backlog-importer/spec.md:142` — FR-041/042 require the importer to check available permission evidence and stop before writes when a prerequisite is missing. AC-013 covers this case.

## Root Cause Hypothesis

**High confidence:** the effective GitHub credential lacks the classic Project write scope. GitHub [documents `read:project` for queries and `project` for queries and mutations](https://docs.github.com/en/issues/planning-and-tracking-with-projects/automating-your-project/using-the-api-to-manage-projects#authentication). Repository access or a Project editor role does not add a missing token grant. The transcript does not identify whether the active credential is stored by `gh` or supplied via an environment variable.

## Proposed Remediation

**Preferred**: Keep the preflight guard. Check the active account and credential source from the same PowerShell session with `gh auth status --hostname github.com` (without `--show-token`). If using a stored GitHub CLI login and authorized to grant Project writes, request the required scope with `gh auth refresh --hostname github.com --scopes project`, then verify it is granted. For `GH_TOKEN` or `GITHUB_TOKEN`, use an approved credential with Project write access to the target instead; those variables override stored login credentials, so refreshing the stored login will not fix the active token. A grant also requires the account to have edit access to the selected Project.

**Files likely to change**: None.

**Tests to add or update**: None. The existing offline tests cover both the denial and the authorized confirmation path.

## Risks & Considerations

- Do not bypass the guard, paste token values, or grant unrelated scopes. A classic `project` grant can apply beyond this test Project wherever the account also has access; request it only with approval.
- Preserve the existing YAML mappings. Before confirming a new Apply, reconcile them with the exact Issue markers and review the plan so it reuses the previously mapped Issues. The preflight rejection confirms an early exit, not end-to-end verification of the live recovery.
- No live GitHub call was made, credentials were not changed, and no source files were modified during this assessment.

## Open Questions

- [NEEDS CLARIFICATION: If the active credential is expected to have Project write access, is the shell using the stored `gh` login or an environment-token override? No token values are needed.]
