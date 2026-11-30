# Implementation Plan: Agent-Assisted Research Idea Refinement

**Branch**: `003-agent-assisted-research-intake` | **Date**: 2026-11-30 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/003-agent-assisted-research-intake/spec.md`

## Summary

Add a local, single-researcher conversation workflow that preserves researcher messages and explicitly shared context, supports agent clarification, and can produce one or more reviewable Question / Observation proposals. Research owns conversation records and approved artifacts. A proposal becomes a `QuestionObservationArtifact` only after individual approval of its identity and storage location. Research-question records are never overwritten, and not-worth-pursuing outcomes remain conversation history without creating an artifact.

The feature follows the existing .NET Clean Architecture and EF Core persistence patterns. It defines a provider-neutral agent boundary but does not select or implement an AI provider. A deployment-supplied adapter is required for live agent responses; until one is configured, the application reports the agent as unavailable rather than returning a fabricated result.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`)

**Primary Dependencies**: Existing ASP.NET Core Blazor Server, EF Core 9, SQL Server provider 9, MudBlazor 7.x, and existing xUnit/FluentAssertions/Moq/bUnit test stack. No AI SDK or provider-specific package is selected.

**Storage**: Existing SQL Server database through `CertusDbContext`. Conversation messages, shared-context metadata, and approved artifact records use relational tables. Shared file bytes and fetched text snapshots use a configured local storage root; the default is `AppData/research-intake` resolved relative to the Dashboard content root. Integration tests use one shared SQLite in-memory connection and `EnsureCreated`.

**Testing**: xUnit for Domain, Application, Infrastructure, Integration, and Architecture projects; bUnit for Dashboard components. Follow the documented CI test order. Use a deterministic fake for the provider-neutral agent boundary; do not make test runs depend on a live provider.

**Target Platform**: Existing single-researcher Certus Dashboard deployment on .NET 10.

**Project Type**: Blazor Server application in the existing Clean Architecture solution.

**Performance Goals**: No workload or latency target is specified. Bound shared context to 10 references and 10 MiB of combined source bytes per conversation; bound URL retrieval and content extraction by the documented feature limits. The application agent port propagates cancellation; the deployment-supplied adapter must document and enforce its own finite provider-call timeout and request/history size budgets because no provider is selected here. Adapter budget failures must be reported before submission without partial or truncated requests. Use sequential awaits with the scoped `CertusDbContext`.

**Constraints**:

- Preserve the initial input exactly; do not trim, translate, or normalize it.
- Keep Research domain behavior independent of provider SDKs and agent orchestration.
- Do not add a new project, service deployment, public HTTP API, provider-selection UI, market-data integration, or external research capability.
- Only researcher-selected files and explicitly supplied URLs may be used. The provider-neutral request separates shared content as untrusted context from agent instructions; every concrete adapter must preserve that boundary and must not discover or crawl sources. Reject unsupported content explicitly and do not silently truncate it.
- Forex is the fixed, displayed research context for every conversation and is included in each agent request. Do not add a market selector or market-data integration.
- Persist approved artifacts only after explicit per-draft approval. The source question is immutable from this workflow.
- Treat the approved artifact storage location as a trimmed 1–200-character logical label, never a filesystem path.
- Enforce at most 10 shared-context references and 10 MiB of combined source content per conversation. Reject over-limit additions visibly and without truncating or silently omitting content.
- Use the existing EF migration and DI composition roots. Keep file paths cross-platform and never derive storage paths from untrusted filenames.
- The repository has no provider runtime today. A deployment-supplied implementation of the provider-neutral agent boundary is a prerequisite for live manual end-to-end testing.

**Scale/Scope**: One local researcher; standalone or question-linked conversations; ordered messages; supported explicitly shared context; multiple independent formulation proposals; per-proposal approval; resumable conversations; and retained not-worth-pursuing outcomes.

## Constitution Check

*Gate before Phase 0 and re-checked after Phase 1 design.*

| Principle / constraint | Check |
|---|---|
| I. Spec-driven development | **PASS** — the active spec contains the clarified workflow, requirements, acceptance criteria, and test mapping. The required tests must be reviewed and explicitly approved before their corresponding implementation tasks begin. |
| II. Clean Architecture and dependency rules | **PASS** — Research owns its records and artifact behavior; provider invocation remains behind an application boundary and Infrastructure adapter. No Domain context references another context's implementation types. |
| III. Research before trading | **PASS** — this feature formulates research questions only; it creates no hypotheses, experiments, strategy decisions, or trading actions. |
| IV. Test-first and coverage gates | **PASS** — configuration and provider API-contract tests T001/T002 are reviewed, approved, and verified failing before implementation tasks T003–T005. User-story tests T006–T016 are reviewed, approved, and verified failing before T017–T037; T016 fails because the required Research aggregate types are absent, then verifies their bounded-context isolation after implementation. T039 verifies the 100% Domain/Application/Infrastructure coverage gate, all Architecture rules, and CI order. |
| V. Progressive autonomy and transparency | **PASS** — the provider disclosure precedes processing, the human approves each artifact, and the researcher decides whether to pursue any idea. |
| Research artifact ownership | **PASS** — the product owner has assigned conversations and approved Question / Observation artifacts to Research in the feature spec. |
| Provider dependency | **EXTERNAL PREREQUISITE** — the feature defines a provider-neutral boundary only. A deployment must supply an adapter and credentials, preserve the untrusted-context/source-scope contract, and document finite call and request-size limits; the feature reports missing configuration explicitly. |
| Persistence, DI, and Blazor constraints | **PASS** — use the existing context, repository, migration, and composition patterns; share the SQLite test connection; avoid concurrent operations on a scoped context. |

**Post-design gate**: PASS, subject to the external provider adapter prerequisite. No constitutional violation or new deployable component is introduced.

## Validation Strategy

Write focused failing tests from the acceptance criteria before implementation:

- **Domain**: verify lifecycle transitions, exact raw-input preservation, optional source-question linking, terminal outcomes, multiple independent proposals, individual approval, and unchanged source questions.
- **Application**: verify requests include the fixed Forex context and only explicitly selected sources, with shared content represented separately as untrusted data; test instruction-like shared text, rejection of untraceable external claims, disclosure of messages/source question/shared content, shared-context ceilings, visible adapter-budget rejection, invalid-response recovery, and unavailable-agent behavior.
- **Infrastructure**: test missing/blank `ResearchIntake` configuration and unusable storage-root behavior before implementing it; verify EF mappings and repositories for conversations, messages, durable proposals/review state, shared-context metadata and aggregate limits, scalar artifact sections, and normalized evidence/related-question children; verify local content references use safe generated storage keys and artifact locations are constrained logical labels.
- **URL security**: test all resolved A/AAAA addresses, reject any non-public result, bind the connection to the vetted resolution, and repeat validation for every redirect, including resolution changes before connection.
- **Integration**: verify conversation and approved-artifact persistence across fresh DbContext/application-host lifetimes using the shared SQLite connection.
- **Component**: verify standalone and question-linked starts, displayed Forex context, disclosure of messages, optional source-question content, and selected shared content before provider submission, message ordering, clarification, multiple draft review, individual approval/rejection, not-worth-pursuing display, resume, and visible failure states.
- **Architecture**: verify the Research aggregate-presence assertion fails before those feature types exist, then verify the aggregates belong to Research, Research has no direct dependency on Coordination or other bounded-context implementation types, and SharedKernel has no dependency on Research.
- **Manual durability check**: verify the deployment adapter conforms to the untrusted-context, source-scope, cancellation, and finite-budget contract; then use it and SQL Server to approve one draft, restart the Dashboard, and confirm pending proposals and approved artifacts remain available.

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
│       │   └── ResearchMarketContext.cs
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
