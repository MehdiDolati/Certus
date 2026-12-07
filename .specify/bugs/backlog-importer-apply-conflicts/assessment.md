# Bug Assessment: Backlog Importer Apply hits Priority and Project permission conflicts

- **Slug**: backlog-importer-apply-conflicts
- **Created**: 2026-12-07
- **Source**: Pasted PowerShell transcript; code inspected at `c6bb759`
- **Verdict**: valid
- **Severity**: high — Apply passed preflight and accepted confirmation, but no item completed successfully. The run could leave Issues and YAML mappings in place without completing Project or parent setup.

## Report (verbatim or summarized)

The user ran `apply` from `D:\Certus` with `docs/backlog/certus-backlog-test.yaml`, repository `MehdiDolati/backlog-importer-test`, and Project `Backlog Importer Test`. Preview planned `RESUME=14` for the Epics and `CREATE=18` for the Features, with no conflicts. After `yes`, Apply reported `CONFLICT=21`, `SKIPPED=11`, and `CREATE=0`, `RESUME=0`, `ALREADY_IMPORTED=0`, `INVALID=0`.

| Items | Reported result |
|---|---|
| E1–E7 | Native Priority POST returned HTTP 422: `"fields" is not a permitted key` and `"issue_field_values" wasn't supplied`. Their 11 Features were skipped because their required Epics were unavailable. |
| E8, E9, E10, E11, E13, E14, E15 | `CONFLICT` with known Issue numbers but no cause. |
| E8.1, E9.1, E10.1, E11.1, E13.1, E14.1, E15.1 | `addProjectV2ItemById` was denied. GitHub reported the effective scopes `gist, read:org, read:project, read:user, repo, workflow`, without `project`. |

The repeated `https://github.com/settings/tokens` link (host: `github.com`) is an account-settings link embedded in the error, not a bug-report source. It was not opened. The public API references below were consulted; no authenticated requests to the target were made.

## Symptom

Apply sends an invalid request when setting native Priority and fails to detect a checkable missing Project write scope before asking for confirmation. It also prints some Epic conflicts without telling the user which operation failed and lets children of those Epics proceed. Expected: preflight stops a known permission denial before any writes; otherwise Apply uses the documented Priority contract and reports the failing operation, known Issue identity, and consistent parent availability.

## Reproduction

1. Reported starting state: the test backlog and Project have 14 discoverable Epic Issues with incomplete import work; preview proposes 18 new Features. The effective classic scope list includes `read:project` but not `project`.
2. The reported command was `dotnet run --project .\tools\Certus.BacklogImporter -- apply --backlog .\docs\backlog\certus-backlog-test.yaml --repository MehdiDolati/backlog-importer-test --project "Backlog Importer Test"`. The user entered `yes` and observed the failures above.
3. Do not rerun that live command for reproduction. The checked-in fixture now has **21 populated mappings** (14 Epics with numbers `#1`–`#14` and seven Features with numbers `#15`–`#21`), and 11 null Feature mappings. This corroborates partial state but does not establish when each Issue was created or its current remote state. Reproduce deterministically with mocked transport responses, using the reported scope list and Priority validation error.

## Suspected Code Paths

- `tools/Certus.BacklogImporter/GitHub/GitHubMutationClient.cs:37` — native Priority uses `POST .../issues/{issue_number}/issue-field-values` but sends `fields`, a string `field_id`, and a nested `single_select_option_id` value. It does not send the API version used for native field discovery. Line 46 is the separate Project add mutation.
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:699` — live Priority recovery expects `field_name` and `value.name`. The documented GET uses `issue_field_id`, `issue_field_name`, numeric `value` for single select, and `single_select_option.name`; the current parser can mistake a set Priority for an unset one.
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:778` — capability discovery checks repository metadata and emits `Unknown` for Project write capability without reading the token's granted scopes. `tools/Certus.BacklogImporter/Import/ApplyCommand.cs:60` discards non-found capability results; `tools/Certus.BacklogImporter/GitHub/Preflight.cs:61` blocks explicit `Unavailable`, not this unknown. The gate at `ApplyCommand.cs:72` can return `3` before confirmation if supplied the correct denial.
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:524` — the Project items query declares `$project` but never uses it. `GitHubReadClient.cs:732` calls that lookup with hard-coded `"Certus"`, not the selected Project, and discards the read failure reason when returning `Unknown` for membership and Status.
- `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs:150` — persists a missing Issue number before downstream operations. At `ImportOrchestrator.cs:420` the final branch can classify metadata conflicts without a `FailureCause` and then register the Epic as `CREATE` for the parent gate. The exception path at line 440 instead blocks the Epic but drops the known Issue and operation context. `tools/Certus.BacklogImporter/Reporting/ImportReport.cs:26` prints only the number and cause provided by those branches.

## Root Cause Hypothesis

- **Priority contracts (high confidence):** the POST envelope and field/value types do not match the [documented add endpoint](https://docs.github.com/en/rest/issues/issue-field-values#add-issue-field-values-to-an-issue) or the [GitHub REST OpenAPI schema](https://github.com/github/rest-api-description/blob/main/descriptions/api.github.com/api.github.com.json). The transcript proves the envelope was rejected; the published schema requires `issue_field_values` entries with integer `field_id` and the option name as string `value`. The [documented GET response](https://docs.github.com/en/rest/issues/issue-field-values#list-issue-field-values-for-an-issue) independently confirms the unsafe readback mismatch. The absence of a version header is a compatibility risk, not proven to be the server-side cause of this 422.
- **Project preflight (high confidence):** readable configuration does not establish write authorization. GitHub [documents](https://docs.github.com/en/issues/planning-and-tracking-with-projects/automating-your-project/using-the-api-to-manage-projects#authentication) `read:project` for queries and `project` for classic credentials that make mutations. The runtime denial identifies the missing scope, and no production preflight check could catch it.
- **Bare conflicts and parent gating (high confidence in the code defect; exact per-Epic operation unknown):** an operation-level conflict reaches final classification with no failure cause; thrown errors take a separate path. This explains why only the first seven Epics blocked their children. Wrong-Project lookup and lost read diagnostics are concrete recovery defects, but the seven bare rows do not identify which operation was in conflict on each Epic.

## Proposed Remediation

**Preferred**:

1. Keep the native **POST** (add without replacing all fields). Pass the discovered option name and a validated numeric field ID, for example `{"issue_field_values":[{"field_id":123,"value":"High"}]}`. Use a consistent documented API version for native field discovery, read, and write. Read back the documented fields by field ID and decode `single_select_option.name`; only a recognized, complete read with no Priority value can establish `Unset`. Do not substitute `PUT`, which replaces all field values, or send an empty POST array, which can clear fields.
2. Before confirmation, check Project write eligibility with read-only evidence for the same effective `gh` credential, host, and selected Project. Parse exact granted classic scope names from [`X-OAuth-Scopes`](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/scopes-for-oauth-apps); if an authoritative classic scope list lacks `project`, return `3` with an actionable reason and perform no GitHub or YAML writes. Check the selected owner's and repository's role/permission signals where exposed. Treat failed required reads and explicit denials as failures; distinguish a genuinely unobservable grant from a denial and report it as unverified, not as a grant. Do not infer credential type from a missing scope header or use a mutation probe.
3. Use the resolved Project ID for membership/Status recovery and a valid query tied to that ID. Keep failed-read diagnostics and do not retry unsafe operations on unreadable state. Preserve known Issue numbers/links and name the failing operation in both exception and non-exception conflicts. Use one parent-availability decision for both paths so a failed required Epic skips its Features, without blocking unrelated items. Keep immediate YAML persistence and exact-marker recovery; report whether creation or mapping persistence had already succeeded rather than implying that zero `CREATE` rows means no writes.

**Files likely to change**:
- `tools/Certus.BacklogImporter/GitHub/GitHubMutationClient.cs`, `IGitHubMutationClient.cs`, and native Priority call sites
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs`, `IGitHubReadClient.cs`, `Preflight.cs`, and read-capability models as needed
- `tools/Certus.BacklogImporter/Import/ApplyCommand.cs`, `ImportOrchestrator.cs`, and `tools/Certus.BacklogImporter/Reporting/ImportReport.cs`
- `tests/Certus.BacklogImporter.Tests/GitHub/` and `tests/Certus.BacklogImporter.Tests/Import/`

**Tests to add or update**:
- Capture actual `gh` argv and JSON through a fake transport. Assert the POST uses the documented `issue_field_values` body, a numeric field ID and `"High"`, not option-ID nesting. Test documented GET responses for matching, different, absent, and unreadable values; an unknown response must not trigger an automatic write.
- Drive the Apply gate with the exact reported classic scopes and otherwise-valid reads: expect exit `3`, a missing-`project` diagnostic, no confirmation prompt, and zero writes. Add controls for `project`, an explicit edit denial, and absent/unobservable grants versus a failed lookup. Preview must remain read-only.
- Verify recovery uses the selected Project ID, not the default title or another Project's status. Confirm read errors remain diagnosable.
- Exercise both thrown and non-throwing Epic conflicts; both keep the Issue identity when known, identify the failing operation, and skip dependent Features. Verify unrelated items continue. Simulate successful creation and YAML persistence followed by a Project add rejection; the report must retain the created Issue number/link and a rerun must not duplicate it.

## Risks & Considerations

- Preserve the 21 populated mappings and verify them against exact stable markers before another confirmed Apply. Do not clear mappings, delete Issues, or change credentials as part of remediation or testing. The earlier YAML prefix-ID bug is a separate failure mode.
- Checking classic scope data catches this reported denial, not every server-side restriction or race. Preserve the spec's distinction between preflight and runtime failures. Fine-grained/App permissions are scoped to the actual repository and Project owner; do not require blanket privileges or infer write access from successful reads. Personal `/user` field discovery describes the authenticated owner, which may differ from the target owner in other runs.
- Applicable importer requirements: FR-016–018 (safe recovery), FR-031 and FR-034–038 (persist early, report partial failures, skip unavailable parents), and FR-041–044 / AC-013 (read-only preflight blocks checkable denials). No live Apply, auth changes, or tests were run for this assessment.

## Open Questions

- [NEEDS CLARIFICATION: What exact revision/worktree ran the command, and were any Issue mappings or importer metadata changed afterward?]
- [NEEDS CLARIFICATION: Which operation states were recorded on the seven Epics with bare conflicts? Sanitized importer metadata or an authorized read-only check can confirm this; no token values are needed.]
