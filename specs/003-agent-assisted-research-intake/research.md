# Research: Agent-Assisted Research Idea Refinement

**Feature**: [spec.md](./spec.md)
**Plan**: [plan.md](./plan.md)

## Decisions

### Assign conversation and artifact records to Research; keep agent/provider behavior outside its domain

- **Decision**: The Research context owns `ResearchConversation` and approved `QuestionObservationArtifact` records. The Research domain contains no provider client or prompt/orchestration code. Agent invocation is behind an application boundary and provider integration boundary; no bounded context references another context's implementation types.
- **Rationale**: The product owner explicitly selected Research ownership for these research records and kept agent orchestration at the Coordination/provider boundary. The Constitution permits only the existing seven contexts and prohibits direct cross-context references.
- **Alternatives considered**: Adding a new bounded context or project was rejected as unnecessary for this local workflow. Putting provider behavior in the Research domain would couple domain rules to an external runtime and was rejected.

### Define an internal, provider-neutral agent port; do not select an SDK

- **Decision**: The feature defines an application-level interface that accepts a typed conversation turn and returns a typed clarification, draft-ready, or not-worth-pursuing result. Requests include fixed `Forex` market context and keep explicitly selected shared content in a distinct untrusted-data field, separate from instructions. The interface propagates cancellation. A deployment-supplied adapter implements the boundary and must preserve the trust/source boundary, avoid source-discovery tools, and document/enforce finite call and request/history size limits. This feature does not select a provider, add a provider SDK, manage credentials, or add provider-selection UI.
- **Rationale**: The product owner chose a provider-neutral boundary. Repository inspection found no AI SDK, chat service, or configured provider runtime in the current solution.
- **Alternatives considered**: Calling a provider directly from a Blazor component or Research aggregate was rejected because it violates dependency boundaries and makes failures difficult to test. Selecting a concrete provider without product authorization was rejected.
- **Operational consequence**: Live agent use requires a separately supplied/configured adapter. Missing registration or configuration must surface as an explicit unavailable-agent error; it must not produce a mock or fabricated result in production. Adapter conformance to the untrusted-content and source-scope requirements is a deployment prerequisite.

### Persist conversation state and approved artifacts through the existing EF Core store

- **Decision**: Add Research repository contracts, EF configurations, repository implementations, and a migration to the existing `CertusDbContext`. Keep messages, shared-context metadata, and approved artifacts in relational tables.
- **Rationale**: The current solution uses SQL Server and EF migrations for the Dashboard and SQLite `EnsureCreated` for integration tests. This meets restart durability without adding a database or service.
- **Alternatives considered**: A separate conversation database or direct EF access from the Dashboard was rejected because neither is needed and both diverge from the current architecture.

### Store explicitly shared content locally and retain provenance

- **Decision**: Store uploaded file bytes and fetched text snapshots under a configurable application data root; store generated opaque storage keys, original names/URLs, media type, size, hash, and extraction status in the database. Retain shared content until the local storage root is manually removed; this feature has no per-file or per-conversation deletion UI. Do not use user filenames as paths. Send conversation messages, the optional source question, and only selected shared content to the agent as part of a researcher-submitted turn after the disclosure identifies what will be processed.
- **Initial supported content**: UTF-8 plain text and Markdown files, up to 5 MiB per file; HTTP(S) links that return readable `text/plain` or `text/html`, up to 2 MiB of response content. Each conversation is limited to 10 shared-context references and 10 MiB of combined source bytes. Reject additions exceeding a per-source or conversation limit with a clear message; never truncate or silently omit content. These limits and formats must be visible in the UI.
- **Rationale**: The existing Dashboard already uses Blazor `InputFile`, and the data-validation feature demonstrates a configurable local storage root. No generic document extraction or file-storage service currently exists.
- **Alternatives considered**: Persisting uploaded content only in Blazor component memory was rejected because it would not survive reloads. Deriving paths from uploaded names was rejected as unsafe. Broad document-format support was deferred because it would require format-specific extraction dependencies.

### Fetch only submitted URLs with defensive network and content limits

- **Decision**: Accept only `http` and `https`; fetch only the exact URLs submitted by the researcher; enforce a 15-second total timeout, a maximum of five redirects, and the 2 MiB response limit. Resolve all A/AAAA records and reject the URL if any answer is not globally routable; connect only to an address from that vetted resolution, preserving the original host for TLS and HTTP host handling. Resolve and validate each redirect target before connecting, and fail closed if the resolution changes before connection. Accept only the supported text media types; do not execute scripts, follow page links, or crawl.
- **Rationale**: The spec permits fetching researcher-provided URLs but excludes independent search/crawling. Backend URL fetching must not turn a user-supplied URL into arbitrary access to local or private network resources.
- **Alternatives considered**: Fetching in the browser or following redirects without revalidation was rejected because it does not provide reliable server-side controls. Crawling linked pages is explicitly out of scope.

### Keep pending proposals distinct from approved artifact records

- **Decision**: Preserve an agent's structured proposal, readiness, and review status as durable conversation content attached to its response for reload and review. Give each proposal a correlation ID that is not an artifact ID. On approval, copy scalar sections to the artifact and materialize evidence and related questions as normalized child records; do not store a second content value object on the artifact. Create a `QuestionObservationArtifact` identity and database record only after the researcher approves that proposal's name and location.
- **Rationale**: The conversation must retain its messages and allow pending review after the agent completes, while the spec prohibits registering an unapproved proposal as a persisted artifact.
- **Alternatives considered**: Creating artifact records at generation time and hiding them from the UI was rejected because it violates the approval gate. Discarding proposals after response was rejected because it prevents review after a reload.

### Treat artifact storage locations as logical labels

- **Decision**: Require a researcher-approved location label, trim surrounding whitespace, and accept 1–200 characters. Persist and display it only as a logical label; never interpret it as a filesystem path.
- **Rationale**: The feature records the researcher's intended location without defining or introducing a filesystem-backed artifact store.
- **Alternatives considered**: Treating researcher input as a path was rejected because the feature does not need file operations for approved artifacts and must not turn user input into a storage path.

### Use synchronous, sequential application calls

- **Decision**: The interactive Dashboard awaits a single agent turn and persistence operations sequentially and propagates cancellation to the agent port. Provider-specific timeout and request/history budgets are enforced and documented by the deployment adapter; URL and content retrieval retain the feature-level limits above. Do not use `Task.WhenAll` over services that share the scoped `CertusDbContext`.
- **Budget failure behavior**: If the provider adapter's configured request/history budget is exceeded, report the failure before provider submission; do not send a partial or truncated request or present the turn as successful. The researcher may retry with fewer selected context sources.
- **Rationale**: The current app is a Blazor Server application with a scoped EF context. Its documented threading constraint forbids concurrent operations on the same context.
- **Alternatives considered**: Background task orchestration or multi-agent fan-out was rejected because neither is required for the single-agent conversation slice.

### No public contract artifact

- **Decision**: Do not add `contracts/`.
- **Rationale**: The feature exposes no public HTTP API or externally consumed schema. Its agent boundary is internal and provider-neutral; a concrete provider adapter is an external prerequisite.

## Repository Evidence

- `src/Certus.Domain/Research/Aggregates/ResearchQuestion.cs` and `src/Certus.Application/Research/` demonstrate the current Research ownership and service patterns.
- `specs/architecture/domain-architecture.md` assigns agent orchestration to Coordination and forbids direct cross-context implementation references.
- `src/Certus.Infrastructure/Persistence/CertusDbContext.cs` is the current relational context; `src/Certus.Infrastructure/DependencyInjection.cs` registers repositories and Infrastructure services.
- `src/Certus.Dashboard/Program.cs` is the application composition root and registers Application services.
- `src/Certus.Dashboard/Components/Pages/ValidationSubmit.razor` demonstrates `InputFile` use and an explicit stream size bound.
- `src/Certus.Dashboard/Program.cs` demonstrates a configurable local storage root for the Validator integration.
- No AI SDK, provider package, chat service, or agent implementation was found in the application, Infrastructure, or Dashboard projects.
- `specs/002-research-question/plan.md` and `research.md` establish the existing plan structure, migration approach, and test conventions.

## Open Prerequisite

The provider-neutral boundary does not itself produce AI responses. Before a live end-to-end run, deployment must supply and register a concrete adapter and configuration. This plan intentionally does not choose a provider or treat an unconfigured provider as a successful response.
