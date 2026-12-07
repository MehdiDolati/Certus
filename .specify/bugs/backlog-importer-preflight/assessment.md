# Bug Assessment: Backlog importer rejects configured GitHub fields

- **Slug**: backlog-importer-preflight
- **Created**: 2026-12-07
- **Source**: pasted text
- **Verdict**: valid
- **Severity**: high

## Report (verbatim or summarized)

Running:

```text
dotnet run --project .\tools\Certus.BacklogImporter -- apply --backlog .\docs\backlog\certus-backlog-test.yaml --repository MehdiDolati/backlog-importer-test --project "Backlog Importer Test"
```

fails preflight with:

```text
Native Issue Types Epic and Feature must both be enabled.
Native Priority field is unavailable.
Project Status options are unavailable.
Preflight failed. No mutations occurred.
```

The reporter says the GitHub project has the Issue Types configured, but the importer cannot proceed.

## Symptom

Apply rejects the repository and Project configuration because it cannot find Issue Types, native Priority, or Project Status options, even when they are configured. The expected behavior is to discover those configured fields and pass preflight, or report a specific read/configuration error if they cannot be read.

## Reproduction

1. Configure the repository with native `Epic` and `Feature` Issue Types and configure native Priority and Project Status.
2. Run the reported `apply` command against that repository and Project.
3. Observe that preflight reports all three settings unavailable and exits without mutations.

The repository and Project configuration were not independently inspected; their configured state is as reported by the user.

## Suspected Code Paths

- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:155` — Project discovery queries the owner’s Projects and identifies the Project, but does not query Issue Type, Priority, or Project Status field configuration.
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs:239` — the discovered environment explicitly initializes Status, Issue Types, and native Priority as `Unknown` with no options.
- `tools/Certus.BacklogImporter/GitHub/Preflight.cs:28` — preflight requires available `Epic` and `Feature` options, an available Priority field, and non-empty Status options, so the placeholder environment necessarily fails all three checks.
- `tools/Certus.BacklogImporter/Import/ApplyCommand.cs:57` — Apply obtains the environment from `DiscoverEnvironmentAsync` and returns before confirmation or mutations when preflight fails.
- `tests/Certus.BacklogImporter.Tests/GitHub/ReadClientTests.cs:10` — current read-client tests cover Project discovery but not discovery of the required field configuration.

## Root Cause Hypothesis

The read client only discovers the Project ID and returns placeholder `Unknown` values for the three configurations that preflight requires. Therefore, the reported errors follow directly from the current implementation, regardless of whether GitHub has those settings configured. Confidence: high.

## Proposed Remediation

**Preferred**: Extend environment discovery to read repository Issue Types, the native Priority field and its supported options, and the selected Project’s Status field and options. Populate `GitHubEnvironment` with the discovered IDs, names, availability, and read evidence; keep unavailable or unreadable results distinct from successfully discovered configuration. Preserve the existing fail-closed preflight behavior when configuration genuinely cannot be verified.

**Files likely to change**:
- `tools/Certus.BacklogImporter/GitHub/GitHubReadClient.cs`
- `tools/Certus.BacklogImporter/Models/BacklogModels.cs` or related read models, only if the existing model cannot represent the required evidence
- `tests/Certus.BacklogImporter.Tests/GitHub/ReadClientTests.cs`
- `tests/Certus.BacklogImporter.Tests/GitHub/PreflightTests.cs`

**Tests to add or update**:
- Given a mocked GitHub response containing enabled `Epic` and `Feature` types, Priority configuration, and Project Status options, verify environment discovery returns those values and preflight succeeds.
- Verify missing or unreadable configuration remains unavailable and preflight fails without treating an API failure as a successful configuration.
- Verify field IDs and option IDs discovered from GitHub are preserved for downstream mutation calls.

## Risks & Considerations

- Repository Issue Types and Project fields are configured at different scopes; queries must use the correct repository and Project rather than assuming matching names imply matching IDs.
- GitHub API access or response shapes may vary by feature availability and permissions. Keep failures explicit and fail closed before mutation.
- The observed preflight behavior makes Apply unusable for this feature, but it does not mutate GitHub; severity is high for the importer workflow and the current failure is data-safe.

## Open Questions

- [NEEDS CLARIFICATION: What GitHub API/CLI version and authentication permissions are available for the test repository?]
- [NEEDS CLARIFICATION: Are the native Issue Type and Priority settings repository-level configurations, and is Project Status a single-select field on the named Project?]
