# Bug Fix: Backlog importer preflight field discovery

- **Slug**: backlog-importer-preflight
- **Fixed**: 2026-12-07
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Environment discovery now reads enabled Issue Types and owner-native Priority fields from GitHub REST, and reads the selected Project’s Status field/options from GraphQL. Preflight uses the discovered IDs and rejects missing or incomplete required options before any mutation.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs` | modified | Discovers user- or organization-owned Issue Types and Issue Fields, queries the selected Project’s single-select fields, preserves IDs/options/evidence, and returns API failures distinctly. |
| `tools/Certus.BacklogImporter/GitHub/Preflight.cs` | modified | Requires all supported Priority and Project Status options in addition to the configured fields and enabled Epic/Feature types. |
| `tests/Certus.BacklogImporter.Tests/GitHub/ReadClientTests.cs` | modified | Covers user/organization API routes, discovered IDs/options, successful preflight, missing settings, and API read failures. |
| `tests/Certus.BacklogImporter.Tests/GitHub/PreflightTests.cs` | modified | Covers rejection when a required Priority or Status option is missing. |

## Diff Highlights

- User-owned configuration reads use `/user/issue-types` and `/user/issue-fields`; organization-owned reads use `/orgs/{owner}/issue-types` and `/orgs/{owner}/issue-fields`.
- Project Status is selected by exact name from the selected Project’s single-select fields, with its field ID and option IDs retained.
- Read-only REST calls specify GitHub API version `2026-03-10`; discovery failures remain failures rather than being converted to empty successful configuration.

## Tests Added or Updated

- `ReadClientTests.DiscoverEnvironment_UserOwnedProject_Should_ReadFieldsAndPassPreflight` — verifies type, Priority, and Status IDs/options are discovered and accepted.
- `ReadClientTests.DiscoverEnvironment_OrganizationOwnedProject_Should_ReturnExactProject` — verifies organization-owned field endpoints are selected.
- `ReadClientTests.DiscoverEnvironment_MissingConfiguration_Should_RemainUnavailableAndFailPreflight` — verifies missing configuration fails closed.
- `ReadClientTests.DiscoverEnvironment_IssueFieldReadFailure_Should_ReturnApiFailure` — verifies permission/read failures are not treated as successful empty configuration.
- `PreflightTests.Preflight_MissingSupportedPriorityOption_Should_Fail` — verifies all supported Priority options are required.
- `PreflightTests.Preflight_MissingSupportedProjectStatusOption_Should_Fail` — verifies all supported Project Status options are required.

## Local Verification

- Commands run: `dotnet test .\tests\Certus.BacklogImporter.Tests\Certus.BacklogImporter.Tests.csproj --no-restore --filter "FullyQualifiedName~ReadClientTests|FullyQualifiedName~PreflightTests"` → passed, 11 tests.
- Commands run: `dotnet test .\tests\Certus.BacklogImporter.Tests\Certus.BacklogImporter.Tests.csproj --no-restore` → passed, 93 tests.
- Commands run: `git diff --check` → passed.
- Manual checks: Confirmed missing configuration and API read failures are rejected before preflight can authorize mutations. The live GitHub Apply command was not run.

## Deviations from Assessment

- Added explicit preflight checks for every supported Priority and Project Status option because the assessment remediation required validating supported options, while the existing preflight only checked field presence/non-empty Status options.

## Follow-ups

- Rerun the reported `apply` command with the intended GitHub authentication and required Issue Fields read permission; confirm preflight discovers the live configuration before approving any mutation.
- `/speckit-bug-test slug=backlog-importer-preflight`
