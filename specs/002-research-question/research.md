# Research: Create and View a Research Question

**Feature**: [spec.md](./spec.md)
**Plan**: [plan.md](./plan.md)

## Decisions

### Keep Research as a logical bounded context in the existing Domain project

- **Decision**: Put the aggregate and repository contract in `Certus.Domain.Research`; do not create a new project or deployment unit.
- **Rationale**: The product owner approved a dedicated Research context. The Constitution and current architecture guidance now include it, while Certus remains a modular monolith.
- **Alternatives considered**: A separate service/project or database was rejected because no independent deployment requirement exists and it would expand this feature beyond its user value.

### Use the existing persistence and repository pattern

- **Decision**: Add the Research entity to the existing `CertusDbContext`, map it through an EF configuration, implement its Domain repository contract in Infrastructure, and add an EF migration for SQL Server.
- **Rationale**: `CertusDbContext` already uses SQL Server and migrations in the Dashboard deployment; the integration test factory uses SQLite with `EnsureCreated`. Existing contexts place repository interfaces in Domain and implementations in Infrastructure.
- **Alternatives considered**: Direct EF access from Application or Dashboard was rejected because it violates the repository and clean-architecture boundaries. A separate store was rejected as unnecessary.

### Follow the existing application-service and Blazor composition patterns

- **Decision**: Implement a Research application service and DTOs, register the service at the Dashboard composition root and repository in Infrastructure DI, then expose a list/create page and a detail page with navigation.
- **Rationale**: Existing features use Application services and Blazor pages, with DI registration in `DependencyInjection.cs` and `Program.cs`. The acceptance scenarios require create, list, and individual view behavior.
- **Alternatives considered**: A new HTTP API or external contract was rejected because no external consumer is part of this feature.

### Preserve valid question text exactly and list newest-first

- **Decision**: Reject null, empty, and whitespace-only input, but preserve all characters of a valid submitted string, including leading/trailing whitespace, line breaks, and non-ASCII text. Order the list by descending creation timestamp.
- **Rationale**: These behaviors were clarified by the product owner and are now explicit in FR-002, FR-010, FR-011, and the acceptance scenarios.
- **Alternatives considered**: Trimming question text or listing oldest-first were rejected by clarification.

### Use a UTC timestamp consistent with existing domain conventions

- **Decision**: Store a required `DateTime` created in UTC, immutable after creation, and render the creation date in the individual question view using the Dashboard's current culture.
- **Rationale**: Existing domain aggregates use `DateTime.UtcNow`; the spec requires a stable creation timestamp and a visible creation date.
- **Alternatives considered**: Adding `DateTimeOffset`, an injectable clock, or separate time-zone configuration is not required by this feature and would add abstractions not used by current domain patterns.

### Surface expected persistence failures without success-shaped fallbacks

- **Decision**: Define an application-level `ResearchQuestionPersistenceException`. The Infrastructure repository wraps recognized EF/database persistence failures in that type while retaining the original exception; the Dashboard catches only this expected type, logs it, and shows an operation-specific failure message. Unrelated exceptions continue to the existing error handling.
- **Rationale**: FR-008 requires explicit save/retrieval failure feedback. This preserves the cause for diagnostics, gives the UI a narrow failure contract, and avoids success-shaped fallbacks or broad catches.
- **Alternatives considered**: A broad catch with a silent default, a fabricated empty list after retrieval failure, exposing provider exceptions directly to the UI, or logging without user feedback were rejected.

### Add no external contracts

- **Decision**: Do not generate a `contracts/` artifact.
- **Rationale**: The feature has no public API, provider integration, or external system consumer. Its interface is an internal Blazor workflow.

## Repository Evidence

- `src/Certus.Infrastructure/Persistence/CertusDbContext.cs` is the current EF context and configures entity mappings from the Infrastructure assembly.
- `src/Certus.Infrastructure/DependencyInjection.cs` registers the context and repository implementations.
- `src/Certus.Infrastructure/Persistence/DatabaseInitializer.cs` applies SQL Server migrations; `Program.cs` skips migrations/seeding in the Testing environment.
- `tests/Certus.IntegrationTests/CustomWebApplicationFactory.cs` shares one open SQLite in-memory connection and uses `EnsureCreated`.
- `src/Certus.Domain/RiskAndPortfolio/Aggregates/Portfolio.cs` demonstrates current `Guid` identity, private setters, and UTC `DateTime` creation conventions.
- `src/Certus.Application/Portfolios/` and `src/Certus.Dashboard/Components/Pages/PortfolioDashboard.razor` demonstrate the Application service and interactive page patterns.
- `tests/Certus.ComponentTests/` uses bUnit 1.35.x with MudBlazor 7.x; component tests are not part of the CI sequence.

## Scope and Open Governance Item

There are no unresolved feature-level technical choices. The product owner authorized this plan against the clarified feature specification and epic roadmap. Broader differences between the roadmap, `docs/product/mvp-scope.md`, and `docs/product/feature-map.md` remain open and are not resolved by this plan; later feature planning must revisit them where they affect scope.
