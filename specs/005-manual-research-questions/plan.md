# Implementation Plan: Manual Research Questions

**Branch**: `005-manual-research-questions` | **Date**: 2026-12-08 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/005-manual-research-questions/spec.md`

## Summary

Verify E1.1 against the [existing Research Question workflow](../002-research-question/spec.md). Reuse the Dashboard's create/list and detail pages, `IResearchQuestionService`, and the existing Research repository and records. Confirm that a solo researcher can save their exact wording and retrieve the same record without AI or an external provider. Add only missing acceptance evidence or the smallest correction demonstrated by a failing acceptance test.

## Technical Context

**Language/Version**: C# targeting .NET 10 (`net10.0`).

**Primary Dependencies**: ASP.NET Core Blazor Server, MudBlazor 7.x, EF Core 9 and its SQL Server provider. No dependency changes.

**Storage**: Existing Certus SQL Server database, `CertusDbContext`, and `ResearchQuestions` migration. Existing in-memory SQLite fixtures validate EF behavior, not process-restart durability of a production deployment.

**Testing**: xUnit, FluentAssertions, Moq, NetArchTest, and isolated Dashboard browser scenarios. The existing Component suite uses bUnit 2.15.2; its results are diagnostic only until the repository reconciles this with the required 1.35.x pin. Do not add a dependency on bUnit 2.x. Exercise process-restart durability using an isolated SQL Server database.

**Target Platform**: The existing Dashboard deployment, including local single-researcher use.

**Project Type**: Blazor Server web application with the existing Clean Architecture layers.

**Performance Goals**: A successful save is visible on the next visit to the list in the same session. No new numerical latency or throughput target.

**Constraints**: Text round-trips verbatim; only blank input is rejected by the question rule. Manual operations stay provider-independent, preserve the existing application and storage boundaries, and do not change the record on read. Persian/English and LTR/RTL are presentation concerns, not stored attributes.

**Scale/Scope**: One researcher; create, list, get by reference, and view only. No new accounts, E1.2 review/edit/status, E1.3 refinement, or new pagination requirement.

## Constitution Check

*Gate before Phase 0 research; rechecked after Phase 1 design.*

| Principle / constraint | Pre-research check | Post-design status |
|---|---|---|
| I. Spec-Driven Development | **Pass** — AC-001 through AC-009 define the acceptance baseline. | **Pass** — The research and quickstart trace the scenarios to evidence. Tests derived from the spec must be approved before a production change. |
| II. Clean Architecture | **Pass** — Keep Research ownership and the existing layers. | **Pass** — No bounded-context references, projects, endpoints, or migrations added. Domain owns the repository contract; Infrastructure implements it. |
| III. Research Before Trading | **Pass** — Record a question, not a research or trading decision. | **Pass** — No extra artifact, experiment, strategy, or trading behavior is introduced. |
| IV. Test-First and Coverage | **Pass** — Reuse coverage and require a failing regression before a change. | **Pass for the design** — Test approval, full CI order and 100% Domain/Application/Infrastructure/architecture gates remain required; the focused run does not establish full coverage. |
| V. Progressive Autonomy and Transparency | **Pass** — Direct human input, with explicit success and failure states. | **Pass** — No provider dependency or automatic refinement; the validation guide includes an isolated zero-call check. |
| Persistence and UI constraints | **Pass** — Reuse the agreed migration, DI and test setup. | **Pass for the design** — Keep sequential awaits, one open SQLite connection per in-memory fixture, and tracker clearing when required. Include targeted checks for overlap in the current UI. |
| Component dependency | Verify the existing pin during research. | **Error — existing repository violation.** [Component tests](../../tests/Certus.ComponentTests/Certus.ComponentTests.csproj#L11) reference bUnit 2.15.2, while the [constitution](../../.specify/memory/constitution.md#architecture-constraints) requires 1.35.x. No waiver is granted. |

**Post-design gate: blocked by the existing bUnit version mismatch.** The E1.1 design introduces no violation. Use integration tests and an isolated browser for new acceptance evidence. Restore the constitution-compliant Component dependency and fixtures in a separate change before treating the repository as compliant; do not resolve this by quietly changing the pin or the constitution in E1.1.

## Validation Strategy

1. Reuse the existing checks mapped in [Phase 0 research](./research.md). The planning run passed 34 Research/Architecture tests and 13 diagnostic Component tests. No SQL Server restart, browser run, or provider-sentinel run was performed.
2. Close the evidence gaps through the [quickstart](./quickstart.md): trace exact readback through the real routes after a SQL Server-backed restart, verify zero provider invocations in both configurations, and check direction readiness. A green in-memory SQLite test is not evidence of process-restart durability.
3. Reproduce the two suspected UI timing issues with controlled delays: submit while the initial list read is pending, and navigate between detail references before the first read finishes. Require no overlapping operations on a shared context and no stale detail for the active reference. These are risks, not reproduced failures.
4. Change production code only when an approved acceptance regression fails. Fix the smallest responsible layer, then rerun focused tests and the required CI sequence with the constitutional coverage gates. If the new evidence passes on existing code, no production change is needed.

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
└── Certus.ComponentTests/Research/
```

**Structure Decision**: Keep the existing layered deployment and database. The [data model](./data-model.md) and [Dashboard contract](./contracts/dashboard-research-questions.md) describe existing boundaries; neither requires a new project, migration, public API, or provider adapter.

## Complexity Tracking

No exception is requested for E1.1. The existing Component dependency mismatch must be resolved, not waived by this plan.
