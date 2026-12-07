# Bug Assessment: YAML Issue-number persistence fails for prefixed item IDs

- **Slug**: yaml-issue-number-persistence
- **Created**: 2026-12-07
- **Source**: pasted text and `docs/backlog/certus-backlog-test.yaml`
- **Verdict**: valid
- **Severity**: high

## Report (verbatim or summarized)

The reported `apply` command planned 32 new backlog items. After confirmation, it reported 14 Epic Issues created but classified as `CONFLICT` because YAML Issue-number persistence failed with `Item '<id>' must contain exactly one issue_number line.` The 18 child Features were then `SKIPPED` because their parent Epics were unavailable.

The supplied test YAML contains parent/child IDs with prefixes, including `E1` and `E1.1`, `E2` and `E2.1`, and `E13` and `E13.1`.

## Symptom

Apply creates an Epic Issue, then fails to persist its number into the YAML mapping when another item ID begins with the same text. This incorrectly marks the Epic as conflicting and causes its dependent Features to be skipped, despite each item having one valid `github.issue_number` scalar.

## Reproduction

1. Use the supplied `docs/backlog/certus-backlog-test.yaml`, which has IDs such as `E1` and `E1.1`, each with `github.issue_number: null`.
2. Run the reported `dotnet run --project .\tools\Certus.BacklogImporter -- apply --backlog .\docs\backlog\certus-backlog-test.yaml --repository MehdiDolati/backlog-importer-test --project "Backlog Importer Test"`.
3. Confirm the plan and observe that created parent Issues fail YAML persistence with “must contain exactly one issue_number line,” while child Features are skipped.

The reported run is direct evidence; it was not repeated because it performs GitHub mutations.

## Suspected Code Paths

- `tools/Certus.BacklogImporter/YAML/BacklogWriter.cs:83` — finds item headers using `Contains("- id: {itemId}")`; for `E1`, this also matches `- id: E1.1`, resetting the target span and counting multiple `issue_number` lines.
- `tools/Certus.BacklogImporter/YAML/BacklogWriter.cs:105` — throws the exact reported exception when the substring-based scan counts more or fewer than one line.
- `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs:150` — calls the writer immediately after Issue creation and turns persistence errors into a conflict; a conflicting Epic makes its dependent Features unavailable.
- `tools/Certus.BacklogImporter/Import/IssueMapper.cs:18` — newly created Issues receive the stable identity marker, which permits marker-based recovery after a failed YAML update.
- `tests/Certus.BacklogImporter.Tests/Import/YamlPersistenceTests.cs:9` — current writer regression coverage only uses a single item, so it does not exercise overlapping/prefix item IDs.

## Root Cause Hypothesis

The YAML structure is valid: the writer first finds exactly one target item and exactly one `issue_number` scalar in its parsed mapping. The subsequent source-text scan uses substring matching for item headers, so a target ID such as `E1` also matches sibling IDs such as `E1.1`; this causes the scan to include multiple mappings and throw. Confidence: high.

## Proposed Remediation

**Preferred**: Make source-line selection identify the exact YAML item mapping, not a substring of its ID. Use source marks or an exact, boundary-aware item-header match, and stop scanning at the next sibling item before considering it as a new target. Preserve the existing source text, comments, and line endings when replacing only the selected scalar.

Also support recovery for the reported partial run: when an existing Issue is rediscovered by its exact stable marker and the YAML mapping is still null, persist that Issue’s number before continuing. This lets a rerun repair the mapping without creating duplicate Issues. Keep failures visible as conflicts with the known Issue number/link.

**Files likely to change**:
- `tools/Certus.BacklogImporter/YAML/BacklogWriter.cs`
- `tools/Certus.BacklogImporter/Import/ImportOrchestrator.cs`
- `tests/Certus.BacklogImporter.Tests/Import/YamlPersistenceTests.cs`
- Import orchestration tests under `tests/Certus.BacklogImporter.Tests/Import/`

**Tests to add or update**:
- Replacing `E1`’s mapping in a YAML document containing `E1`, `E1.1`, `E1.2`, and `E2` changes only the `E1` scalar and preserves sibling values, comments, and line endings.
- Replacing IDs that share prefixes, including `E1`/`E1.1` and `E13`/`E13.1`, succeeds without counting sibling mappings.
- When a marked existing Issue is rediscovered with a null YAML mapping, Apply persists its Issue number and resumes that Issue rather than creating a duplicate.
- When persistence during that recovery fails, report a conflict with the already-created Issue number/link and do not claim success.

## Risks & Considerations

- The reported run has already created 14 Epic Issues in GitHub; the test YAML still showed null mappings when inspected. Avoid rerunning against the same target until recovery behavior and existing markers are reviewed.
- Exact-header parsing must preserve supported quoted/scalar IDs and must not mistake comments or nested `github.issue_number` lines for item boundaries.
- Recovery must only map an Issue selected by the exact stable marker or validated existing mapping; never infer identity from title similarity.

## Open Questions

- [NEEDS CLARIFICATION: Have there been retries or manual edits to the test YAML or the 14 created Issues since the reported run?]
