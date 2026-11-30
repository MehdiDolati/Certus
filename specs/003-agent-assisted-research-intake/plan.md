# Implementation Plan: Agent-Assisted Research Idea Refinement

**Branch**: `003-agent-assisted-research-intake` | **Date**: 2026-11-30 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/003-agent-assisted-research-intake/spec.md`

## Summary

Add a local, single-researcher conversation workflow that preserves researcher messages and explicitly shared context, supports agent clarification, and can produce one or more reviewable Question / Observation proposals. Research owns conversation records and approved artifacts. A proposal becomes a `QuestionObservationArtifact` only after individual approval of its identity and storage location. Research-question records are never overwritten, and not-worth-pursuing outcomes remain conversation history without creating an artifact.

The feature follows the existing .NET Clean Architecture and EF Core persistence patterns. It defines a provider-neutral agent boundary but does not select or implement an AI provider. A deployment-supplied adapter is required for live agent responses; until one is configured, the application reports the agent as unavailable rather than returning a fabricated result.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`)

**Primary Dependencies**: Existing ASP.NET Core Blazor Server, EF Core 9, SQL Server provider 9, MudBlazor 7.x, and existing xUnit/FluentAssertions/Moq/bUnit test stack. No AI SDK or provider-specific package is selected.

**Storage**: Existing SQL Server database through `CertusDbContext`. Conversation messages, shared-context metadata, and approved artifact records use relational tables. Shared file bytes and fetched text snapshots use a configured local storage root under the application data directory. Integration tests use one shared SQLite in-memory connection and `EnsureCreated`.

**Testing**: xUnit for Domain, Application, Infrastructure, Integration, and Architecture projects; bUnit for Dashboard components. Follow the documented CI test order. Use a deterministic fake for the provider-neutral agent boundary; do not make test runs depend on a live provider.

**Target Platform**: Existing single-researcher Certus Dashboard deployment on .NET 10.

**Project Type**: Blazor Server application in the existing Clean Architecture solution.

**Performance Goals**: No workload or latency target is specified. Keep provider calls, URL retrieval, and content extraction bounded with explicit timeouts and size limits. Use sequential awaits with the scoped `CertusDbContext`.

**Constraints**:

- Preserve the initial input exactly; do not trim, translate, or normalize it.
- Keep Research domain behavior independent of provider SDKs and agent orchestration.
- Do not add a new project, service deployment, public HTTP API, provider-selection UI, market-data integration, or external research capability.
- Only researcher-selected files and explicitly supplied URLs may be used. Treat their content as untrusted context, reject unsupported content explicitly, and do not silently truncate it.
- Persist approved artifacts only after explicit per-draft approval. The source question is immutable from this workflow.
- Use the existing EF migration and DI composition roots. Keep file paths cross-platform and never derive storage paths from untrusted filenames.
- The repository has no provider runtime today. A deployment-supplied implementation of the provider-neutral agent boundary is a prerequisite for live manual end-to-end testing.

**Scale/Scope**: One local researcher; standalone or question-linked conversations; ordered messages; supported explicitly shared context; multiple independent formulation proposals; per-proposal approval; resumable conversations; and retained not-worth-pursuing outcomes.

## Constitution Check

*Gate before Phase 0 and re-checked after Phase 1 design.*

| Principle / constraint | Check |
|---|---|
| I. Spec-driven development | **PASS** — the active spec contains the clarified workflow, requirements, acceptance criteria, and test mapping. Implementation must begin with failing tests from those criteria. |
| II. Clean Architecture and dependency rules | **PASS** — Research owns its records and artifact behavior; provider invocation remains behind an application boundary and Infrastructure adapter. No Domain context references another context's implementation types. |
| III. Research before trading | **PASS** — this feature formulates research questions only; it creates no hypotheses, experiments, strategy decisions, or trading actions. |
| IV. Test-first and coverage gates | **PASS** — add focused tests across Domain, Application, Infrastructure, Integration, Component, and Architecture projects; preserve coverage targets and CI order. |
| V. Progressive autonomy and transparency | **PASS** — the provider disclosure precedes processing, the human approves each artifact, and the researcher decides whether to pursue any idea. |
| Research artifact ownership | **PASS** — the product owner has assigned conversations and approved Question / Observation artifacts to Research in the feature spec. |
| Provider dependency | **EXTERNAL PREREQUISITE** — the feature defines a provider-neutral boundary only. A deployment must supply its concrete adapter and credentials; the feature reports missing configuration explicitly. |
| Persistence, DI, and Blazor constraints | **PASS** — use the existing context, repository, migration, and composition patterns; share the SQLite test connection; avoid concurrent operations on a scoped context. |

**Post-design gate**: PASS, subject to the external provider adapter prerequisite. No constitutional violation or new deployable component is introduced.

## Validation Strategy

Write focused failing tests from the acceptance criteria before implementation:

- **Domain**: verify lifecycle transitions, exact raw-input preservation, optional source-question linking, terminal outcomes, multiple independent proposals, individual approval, and unchanged source questions.
- **Application**: verify agent-boundary requests contain only current conversation and explicitly selected context; verify disclosure gating, draft shape and quality checks, failure handling, resume behavior, and no success-shaped fallback when the agent is unavailable.
- **Infrastructure**: verify EF mappings and repositories for conversations, messages, shared-context metadata, artifact sections, and artifact relationships; verify local content references use safe generated storage keys.
- **Integration**: verify conversation and approved-artifact persistence across fresh DbContext/application-host lifetimes using the shared SQLite connection.
- **Component**: verify standalone and question-linked starts, disclosure before provider submission, message ordering, clarification, multiple draft review, individual approval/rejection, not-worth-pursuing display, resume, and visible failure states.
- **Architecture**: verify Research has no direct dependency on Coordination or other bounded-context implementation types and SharedKernel has no dependency on Research.
- **Manual durability check**: use the configured deployment adapter and SQL Server, approve one draft, restart the Dashboard, and confirm the conversation and artifact remain available.

## Project Structure

### Documentation (this feature)

```text
specs/003-agent-assisted-research-intake/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── tasks.md             # Created only by /speckit-tasks
```

No `contracts/` directory is required: the provider-neutral agent boundary is an internal application integration point, not a public API.

### Source Code (repository root)

```text
src/
├── Certus.Domain/
│   └── Research/
│       ├── Aggregates/
│       │   ├── ResearchConversation.cs
│       │   └── QuestionObservationArtifact.cs
│       ├── Entities/
│       │   ├── ResearchConversationMessage.cs
│       │   ├── ResearchConversationProposal.cs
│       │   ├── SharedContextReference.cs
│       │   └── FormulationEvidence.cs
│       ├── ValueObjects/
│       │   └── QuestionObservationContent.cs
│       ├── Enums/
│       └── Repositories/
├── Certus.Application/
│   └── Research/
│       ├── DTOs/
│       ├── Exceptions/
│       ├── Ports/                    # Provider-neutral agent boundary
│       └── ResearchConversationService.cs
├── Certus.Infrastructure/
│   ├── Migrations/
│   ├── Persistence/
│   │   ├── Configurations/Research/
│   │   └── Repositories/Research/
│   └── Research/                     # Shared-content storage and retrieval adapters
└── Certus.Dashboard/
    ├── Components/Pages/ResearchConversation*.razor
    └── Program.cs

tests/
├── Certus.Domain.Tests/Research/
├── Certus.Application.Tests/Research/
├── Certus.Infrastructure.Tests/Persistence/Research/
├── Certus.IntegrationTests/Research/
├── Certus.ComponentTests/Research/
└── Certus.ArchitectureTests/
```

**Structure Decision**: Extend the existing modular monolith. Research owns persistence-facing domain records and approved formulation artifacts. Application coordinates the Research use case through a provider-neutral port; Infrastructure supplies persistence and shared-content adapters. Do not add a project or a public API. Keep provider-specific orchestration outside the Research domain and avoid direct bounded-context type dependencies.

## Complexity Tracking

No constitutional violations. The relational conversation model and local shared-content storage are required for restart durability. A provider SDK or provider-specific adapter is deliberately not added by this feature.
