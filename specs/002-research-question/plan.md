# Implementation Plan: Create and View a Research Question

**Branch**: `002-research-question` | **Date**: 2026-11-29 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/002-research-question/spec.md`

## Summary

Add a human-operated research-question workflow: create a question, list saved questions newest-first, and open a question to view its exact text and creation date. Implement `ResearchQuestion` in the approved logical Research context, persist it through the existing EF Core `CertusDbContext`, expose it through the existing Domain -> Application -> Infrastructure -> Blazor layers, and add no new project, separately deployed service, provider, or external API.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`)

**Primary Dependencies**: ASP.NET Core Blazor Server, EF Core 9, SQL Server provider 9, MudBlazor 7.x; xUnit, FluentAssertions, Moq, and bUnit 1.35.x for tests.

**Storage**: Existing SQL Server database through `CertusDbContext`; SQLite in-memory is used by integration tests and must share one open connection for the test lifetime.

**Testing**: xUnit. Domain, Application, Infrastructure, Integration, and Architecture projects follow the documented CI order; Component tests are available for the interactive UI but are not part of CI.

**Target Platform**: Existing Certus Dashboard deployment on .NET 10; local/single-researcher use.

**Project Type**: Blazor Server web application with Clean Architecture projects.

**Performance Goals**: No domain-specific latency or scale target is specified. The initial workflow is a small local research list; do not add pagination, caching, or performance infrastructure without evidence.

**Constraints**: Preserve valid submitted text exactly, including outer whitespace, line breaks, and Unicode; reject only null/empty/whitespace-only questions. Do not impose an unspecified maximum length. Use the existing SQL Server migration path; keep test startup on SQLite `EnsureCreated`. Blazor operations using the scoped context must remain sequential. Exclude AI, provider ingestion, backtesting, trading operations, multi-user identity, and editing/deletion.

**Scale/Scope**: One researcher; create, list, and view question records. Duplicate question text is allowed and each record has its own identity.

## Constitution Check

*Gate before Phase 0 and re-checked after Phase 1 design.*

| Principle / constraint | Check |
|---|---|
| I. Spec-driven development | **PASS** — the feature has a clarified spec with measurable acceptance scenarios. Implementation must begin with failing tests from those scenarios. |
| II. Clean Architecture and dependency rules | **PASS** — Research is a logical namespace in the existing Domain project; the repository contract stays in Domain, the EF implementation in Infrastructure, and the UI uses an Application service. No cross-context implementation references or new project are required. |
| III. Research before trading | **PASS** — this feature records a question only; it creates no hypothesis, conclusion, strategy, approval, or trading action. |
| IV. Test-first and coverage gates | **PASS** — add focused Domain, Application, Infrastructure, Integration, Component, and Architecture coverage; preserve required 100% Domain/Application/Infrastructure coverage and CI test order. |
| V. Progressive autonomy and transparency | **PASS** — input and review are entirely human-driven; no AI or autonomous action is introduced. |
| Research-context ownership | **PASS** — approved by the product owner, recorded in the Constitution and architecture docs, and constrained to research-question ownership for this feature. |
| Persistence, DI, and Blazor constraints | **PASS** — use the existing context and migration path, register dependencies at the existing composition roots, share the SQLite test connection, clear tracking when required, and avoid concurrent scoped-context operations. |

**Post-design gate**: PASS. No constitutional violations or unjustified complexity are introduced.

**Scope governance note**: The product owner authorized this plan against this feature's clarified spec and the epic roadmap only. The broader roadmap/MVP and feature-map reconciliation remains open and must be resolved before planning features whose scope depends on it.

## Validation Strategy

Write and verify failing tests before implementation:

- **Domain**: reject empty and whitespace-only text; preserve valid text exactly; verify stable identity and UTC creation time.
- **Application**: verify create/read/list behavior and that persistence failures are not converted into success.
- **Infrastructure and Integration**: verify EF mapping, round-trip preservation, duplicate records, newest-first ordering, and retrieval through a fresh DbContext. Run against the shared SQLite connection and generate the SQL Server migration.
- **Component**: verify required-input feedback, empty state, successful create, list ordering, detail content/date, and visible save/retrieval failure states.
- **Architecture**: verify Research has no direct dependency on other bounded-context namespaces, other contexts do not depend on Research implementation types, and SharedKernel does not depend on Research.
- **Durability smoke test**: follow [quickstart.md](./quickstart.md) against configured SQL Server and restart the Dashboard between create and retrieval.

## Project Structure

### Documentation (this feature)

```text
specs/002-research-question/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── tasks.md             # Not created by this planning workflow
```

No `contracts/` directory is required: this feature exposes no external API or integration contract.

### Source Code (repository root)

```text
src/
├── Certus.Domain/
│   └── Research/
│       ├── Aggregates/ResearchQuestion.cs
│       └── Repositories/IResearchQuestionRepository.cs
├── Certus.Application/
│   └── Research/
│       ├── DTOs/
│       ├── Exceptions/ResearchQuestionPersistenceException.cs
│       ├── IResearchQuestionService.cs
│       └── ResearchQuestionService.cs
├── Certus.Infrastructure/
│   ├── Migrations/                  # Generated EF migration and model snapshot
│   └── Persistence/
│       ├── Configurations/ResearchQuestionConfiguration.cs
│       ├── Repositories/Research/ResearchQuestionRepository.cs
│       └── CertusDbContext.cs
└── Certus.Dashboard/
    ├── Components/Pages/
    │   ├── ResearchQuestions.razor
    │   └── ResearchQuestionDetail.razor
    ├── Components/Layout/NavMenu.razor
    └── Program.cs

tests/
├── Certus.Domain.Tests/Research/
├── Certus.Application.Tests/Research/
├── Certus.Infrastructure.Tests/Persistence/
├── Certus.IntegrationTests/
├── Certus.ComponentTests/Research/
└── Certus.ArchitectureTests/
```

**Structure Decision**: Follow the existing layered modular-monolith layout. Add one logical Research area within the Domain and Application projects, one EF repository/configuration in Infrastructure, and two interactive Dashboard pages under the existing route/navigation structure. Do not create a Research project, separate database, service, or public API.

## Complexity Tracking

No constitution violations. No additional project, service, framework, or infrastructure is justified for this feature.
