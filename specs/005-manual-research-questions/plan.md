# Implementation Plan: Manual Research Questions

**Branch**: `005-manual-research-questions` | **Date**: 2026-12-08 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/005-manual-research-questions/spec.md`

## Summary

Reuse the implemented [Research Question workflow](../002-research-question/spec.md) and its
[approved clarifications](./spec.md#clarifications). The direct create/list/detail workflow and
its acceptance tests are unchanged by this planning pass. T023 is the only open task; migrate
its release verification to [Constitution v2.0.0, Principle IV](../../.specify/memory/constitution.md#iv-test-first-and-scoped-100-coverage-non-negotiable)
without discarding the earlier results or reopening completed tasks.

## Technical Context

**Language/Version**: C# targeting .NET 10 (`net10.0`), with PowerShell for test orchestration.

**Primary Dependencies**: ASP.NET Core Blazor Server, MudBlazor 7.x, EF Core 9 and its SQL Server provider. No production dependency changes.

**Storage**: Existing Certus SQL Server database, `CertusDbContext`, and `ResearchQuestions` migration. The open form's draft is transient; no persisted draft or schema change is needed. In-memory SQLite fixtures validate EF behavior, not process-restart durability.

**Testing**: xUnit, FluentAssertions, Moq, NetArchTest, and the existing Playwright Dashboard E2E project. Use isolated loopback hosts for controlled browser cases and isolated SQL Server for process-restart durability. The Component suite uses bUnit 1.35.x with AngleSharp 1.5.0 after the separate compatibility repair. Do not add coverage that depends on bUnit 2.x.

**Scoped Coverage Tooling (planned)**: Reuse Coverlet 6.0.4 and capture native point-level
JSON from one verified Release build. Implement a small .NET 10 verifier with strict JSON and
PE/PDB validation, plus a PowerShell collection runner for Windows and Ubuntu CI. Define a
separate full-scope collection profile; the existing settings and reports are historical for
this gate. See the [verification contract](./contracts/scoped-coverage.md).

**Target Platform**: The existing Dashboard deployment, including local single-researcher use.

**Project Type**: Blazor Server web application with the existing Clean Architecture layers.

**Performance Goals**: A successful save is visible on the next visit to the list in the same session. No new numerical latency or throughput target.

**Constraints**: Text round-trips verbatim; only blank input is rejected by the question rule. Keep the initial list read and submission sequential on the shared scoped context. Manual operations remain provider-independent and do not change the record on read. Persian/English and LTR/RTL are presentation concerns, not stored attributes.

**Scale/Scope**: One researcher; create, list, get by reference, and view only. No new accounts,
E1.2 review/edit/status, E1.3 refinement, or new pagination requirement. The release verification
covers the three production layers as required by the constitution, not just changed E1.1 files.

## Constitution Check

*Gate before Phase 0 research; rechecked after Phase 1 design.*

| Principle / constraint | Pre-research check | Post-design status |
|---|---|---|
| I. Spec-Driven Development | **Pass** — AC-001 through AC-009 define the acceptance baseline. | **Pass for the design** — Retain the approved Test Mapping and regressions. Write and approve verification-tool tests before implementing the verifier; require approval for any new production behavior tests. |
| II. Clean Architecture | **Pass** — Keep Research ownership and the existing layers. | **Pass** — No bounded-context references, production projects, endpoints, or migrations added. Verification tools are outside the application dependency graph. |
| III. Research Before Trading | **Pass** — Record a question, not a research or trading decision. | **Pass** — No extra artifact, experiment, strategy, or trading behavior is introduced. |
| IV. Test-First and Scoped 100% Coverage | **Pending verification** — Historical per-suite percentages do not prove v2.0.0 compliance. | **Design aligned; release gate open** — Require valid same-build evidence, raw and adjusted line and branch results, and 100% after only reviewed exceptions. All NetArchTest rules still pass as a required check. |
| V. Progressive Autonomy and Transparency | **Pass** — Direct human input, with explicit success and failure states. | **Pass** — Saving and retrying require explicit submission. Loading never queues a save, and the manual path calls no provider. |
| Persistence and UI constraints | **Pass** — Reuse the agreed migration, DI and test setup. | **Pass for the design** — Keep sequential awaits, one open SQLite connection per in-memory fixture, and tracker clearing when required. Retain the verified list, detail, and restart checks. |
| Component dependency | The existing bUnit 2.15.2 pin did not satisfy the [constitution](../../.specify/memory/constitution.md#architecture-constraints). | **Pass** — The separately reviewed [PR #71](https://github.com/MehdiDolati/Certus/pull/71) restores bUnit 1.35.x and compatible fixtures. The full Component suite passed on `005-manual-research-questions`. |

**Post-design gate: ready for verification-tooling work; release is blocked.** T001–T022 and
reviewer sign-off are preserved. No exceptions are approved by this plan. T023 requires a
validated verifier, a reviewed ledger, and a new passing run under v2.0.0; prior failing coverage
results stay historical. Do not mark T023 complete from this plan alone.

## Validation Strategy

The [quickstart](./quickstart.md) records the verified bUnit repair (44 Component tests), the
pre-fix and passing 17-case feature runs, the isolated SQL Server process restart, and the prior
CI-order results. Retain the required regressions, provider independence, direction readiness,
and separate SQL Server restart evidence. Any new production fix still requires a reproduced,
approved acceptance regression; leave passing behavior unchanged.

### T023 — scoped coverage verification

1. Implement and test the [verification contract](./contracts/scoped-coverage.md). Prove that the
   pinned full-scope inventory matches the production artifacts and native branch coordinates.
   Missing or ambiguous points, unmatched artifacts, and malformed or unapproved exceptions must
   stop verification. Do not substitute historical Cobertura counts for a native point inventory.
2. Align `AGENTS.md`, `ARCHITECTURE_PLAN.md`, `specs/README.md`, and the coverage portion of
   `.github/workflows/build.yml` with v2.0.0 during implementation. Preserve workflow triggers,
   restore/Release build, Domain → Application → Infrastructure → Integration → Architecture
   order, and the publish dependency on a passing gate. Confirm CI uses an SDK supporting
   `net10.0`; if setup is incompatible, record and resolve that prerequisite explicitly.
3. Collect from one verified Release build. Report raw missed points and distinguish reachable
   behavior needing tests from candidate exceptions. Test EF materialization at the appropriate
   integration boundary. Document and obtain review for exact exceptions in the ledger before
   applying them; no approval or broader file filter is carried over from the old runsettings.
4. Verify the required test results and produce raw and adjusted line and branch counts per layer.
   The gate requires 100% adjusted line and branch coverage in each layer, no unresolved input or
   instrumentation gaps, and passing required behavioral evidence. A missing or skipped check is
   not a pass. Keep T023 unchecked otherwise.

## Project Structure

### Documentation (this feature)

```text
specs/005-manual-research-questions/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── dashboard-research-questions.md
│   └── scoped-coverage.md
└── tasks.md                           # Phase 2 output, not generated by this plan
```

### Source Code (repository root)

```text
src/
├── Certus.Domain/Research/
│   ├── Aggregates/ResearchQuestion.cs
│   └── Repositories/IResearchQuestionRepository.cs
├── Certus.Application/Research/
│   ├── IResearchQuestionService.cs
│   ├── ResearchQuestionService.cs
│   ├── DTOs/
│   └── Exceptions/
├── Certus.Infrastructure/
│   ├── DependencyInjection.cs
│   ├── Migrations/
│   └── Persistence/
│       ├── CertusDbContext.cs
│       ├── Configurations/ResearchQuestionConfiguration.cs
│       └── Repositories/Research/ResearchQuestionRepository.cs
└── Certus.Dashboard/
    ├── Program.cs
    └── Components/
        ├── Layout/NavMenu.razor
        └── Pages/
            ├── ResearchQuestions.razor
            └── ResearchQuestionDetail.razor

tests/
├── Certus.Domain.Tests/Research/
├── Certus.Application.Tests/Research/
├── Certus.Infrastructure.Tests/Persistence/
├── Certus.IntegrationTests/
├── Certus.ArchitectureTests/
├── Certus.E2ETests/Research/           # planned feature fixtures in the existing Playwright project
└── Certus.ComponentTests/Research/
```

**Structure Decision**: Keep the existing layered deployment and database. The [data model](./data-model.md) and [Dashboard contract](./contracts/dashboard-research-questions.md) require no new project, migration, public API, or production provider adapter. Faults, delays, and recording adapters are test-only.

**Planned T023 paths**: Add the verifier and its fixture tests under `tools/Certus.CoverageVerifier/`
and `tests/Certus.CoverageVerifier.Tests/`, with orchestration under `tools/coverage/`. The raw
profile and reviewed ledger are `coverage/scoped.runsettings` and `coverage/scoped-exceptions.json`.
Run verifier tests as additional tooling checks without replacing or reordering the five current
suites. Put run-specific manifests, inventories and reports under ignored `TestResults/`.

## Complexity Tracking

No constitutional waiver or coverage exception is approved by this plan. The independent
inventory adapter and scoped verifier are test tooling needed to prove the gate without hiding
points. They do not add production dependencies or change the separately repaired Component suite.
