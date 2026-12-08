# Implementation Plan: Manual Research Questions

**Branch**: `005-manual-research-questions` | **Date**: 2026-12-08 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/005-manual-research-questions/spec.md`

## Summary

Verify E1.1 against the [existing Research Question workflow](../002-research-question/spec.md). Reuse the Dashboard's create/list and detail pages, `IResearchQuestionService`, and the existing Research repository and records. The [approved clarifications](./spec.md#clarifications) keep the exact draft in the open form after a failed save, for manual retry only. During the initial list load, the form remains editable while **Save** is disabled with a loading explanation. Either a successful load or a load error restores manual saving; nothing is queued or saved automatically.

Add only missing acceptance evidence or the smallest correction demonstrated by a failing acceptance test. The manual flow remains independent of AI and external providers.

## Technical Context

**Language/Version**: C# targeting .NET 10 (`net10.0`).

**Primary Dependencies**: ASP.NET Core Blazor Server, MudBlazor 7.x, EF Core 9 and its SQL Server provider. No dependency changes.

**Storage**: Existing Certus SQL Server database, `CertusDbContext`, and `ResearchQuestions` migration. The open form's draft is transient; no persisted draft or schema change is needed. In-memory SQLite fixtures validate EF behavior, not process-restart durability.

**Testing**: xUnit, FluentAssertions, Moq, NetArchTest, and the existing Playwright Dashboard E2E project. Use isolated loopback hosts for controlled browser cases and isolated SQL Server for process-restart durability. The existing Component suite uses bUnit 2.15.2; its results are diagnostic only until the repository reconciles this with the required 1.35.x pin. Do not add coverage that depends on bUnit 2.x.

**Target Platform**: The existing Dashboard deployment, including local single-researcher use.

**Project Type**: Blazor Server web application with the existing Clean Architecture layers.

**Performance Goals**: A successful save is visible on the next visit to the list in the same session. No new numerical latency or throughput target.

**Constraints**: Text round-trips verbatim; only blank input is rejected by the question rule. Keep the initial list read and submission sequential on the shared scoped context. Manual operations remain provider-independent and do not change the record on read. Persian/English and LTR/RTL are presentation concerns, not stored attributes.

**Scale/Scope**: One researcher; create, list, get by reference, and view only. No new accounts, E1.2 review/edit/status, E1.3 refinement, or new pagination requirement.

## Constitution Check

*Gate before Phase 0 research; rechecked after Phase 1 design.*

| Principle / constraint | Pre-research check | Post-design status |
|---|---|---|
| I. Spec-Driven Development | **Pass** — AC-001 through AC-009 define the acceptance baseline. | **Pass for the design** — Apply the clarified AC-003 and AC-005. Record the [Test Mapping](../README.md#how-specs-map-to-tests) and get approval for the relevant tests before any production change. |
| II. Clean Architecture | **Pass** — Keep Research ownership and the existing layers. | **Pass** — No bounded-context references, projects, endpoints, or migrations added. Domain owns the repository contract; Infrastructure implements it. |
| III. Research Before Trading | **Pass** — Record a question, not a research or trading decision. | **Pass** — No extra artifact, experiment, strategy, or trading behavior is introduced. |
| IV. Test-First and Coverage | **Pass** — Reuse coverage and require a failing regression before a change. | **Pass for the design** — Test approval, full CI order and 100% Domain/Application/Infrastructure/architecture gates remain required; the focused run does not establish full coverage. |
| V. Progressive Autonomy and Transparency | **Pass** — Direct human input, with explicit success and failure states. | **Pass** — Saving and retrying require explicit submission. Loading never queues a save, and the manual path calls no provider. |
| Persistence and UI constraints | **Pass** — Reuse the agreed migration, DI and test setup. | **Pass for the design** — Keep sequential awaits, one open SQLite connection per in-memory fixture, and tracker clearing when required. Verify the initial list save restriction and controlled detail-response ordering. |
| Component dependency | Verify the existing pin during research. | **Error — existing repository violation.** [Component tests](../../tests/Certus.ComponentTests/Certus.ComponentTests.csproj#L11) reference bUnit 2.15.2, while the [constitution](../../.specify/memory/constitution.md#architecture-constraints) requires 1.35.x. No waiver is granted. |

**Post-design gate: blocked by the existing bUnit version mismatch.** The E1.1 design introduces no violation. Restore the constitution-compliant Component dependency and fixtures in a separate change before implementation; do not change the pin or the constitution in E1.1. Keep [reviewer sign-off](./checklists/manual-workflow.md) separate from runtime acceptance evidence; neither is substituted by this plan refresh.

## Validation Strategy

1. Reuse the existing checks mapped in [Phase 0 research](./research.md). The earlier planning run passed 34 Research/Architecture tests and 13 diagnostic Component tests. No tests were rerun for this refresh.
2. Complete the acceptance-criterion-to-test-method mapping and review the relevant tests before any production fix. Record runtime results separately from specification review.
3. Use the [quickstart](./quickstart.md#3-verify-degraded-cases-and-presentation) for the controlled browser cases. For AC-003, inject a pre-commit failure and verify exact draft retention and no background retry, then recover with a manual save. For AC-005, hold the initial list request pending and verify the editable form, disabled **Save**, and loading explanation. Resolve the request successfully and with an error in separate runs. Neither can start a save on its own.
4. Retain the detail-response ordering, provider-independence, actual SQL Server-backed restart, and direction-readiness checks. Use a server-side observation point at each applicable provider boundary; a passing test against a single fake agent is insufficient. Assign any reproduced failure to the responsible route or layer.
5. Change production code only after an approved acceptance regression fails for the expected reason. Keep changes at the smallest responsible layer, then rerun the focused regressions and full CI sequence with the constitutional coverage gates. If existing code passes the relevant checks, leave it in place.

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
│   └── dashboard-research-questions.md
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

## Complexity Tracking

No exception is requested for E1.1. The existing Component dependency mismatch must be resolved, not waived by this plan.
