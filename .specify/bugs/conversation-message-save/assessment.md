# Bug Assessment: Research conversation message is not saved

- **Slug**: conversation-message-save
- **Created**: 2026-12-01
- **Source**: Pasted text and `https://localhost:7270/research/conversations/b2e24d0e-1b38-4d9f-ab77-ff335ef70e91`
- **Verdict**: likely valid, needs reproduction
- **Severity**: high

## Report (verbatim or summarized)

The researcher submits a message on the specified research conversation and sees:

> The database operation was expected to affect 1 row(s), but actually affected 0 row(s); data may have been modified or deleted since entities were loaded. See https://go.microsoft.com/fwlink/?LinkId=527962 for information on understanding and handling optimistic concurrency exceptions.

The message does not appear to be saved.

The reporter also says they opened the conversation from the UI and did not modify the database between navigation and submission.

The supplied URL's host is `localhost`. Per the URL trust policy it was not fetched (`auto-refused: loopback host`); the pasted report was assessed instead.

## Symptom

Submitting a message for a conversation opened from the UI results in an EF Core optimistic-concurrency exception and the message is reportedly absent afterward, despite no user-directed database change between navigation and submission. The expected behavior is for the researcher message to persist and appear in the conversation, or for a clear conflict to be reported without claiming success.

## Reproduction

1. Open the supplied research-conversation URL.
2. Enter a message and submit it.
3. Observe the reported concurrency exception and check whether the message appears after reloading.

The exact message content, whether another tab/request or background process was editing the same conversation, and whether the conversation still exists in the database at the moment of saving are [NEEDS CLARIFICATION].

## Suspected Code Paths

- `src/Certus.Application/Research/ResearchConversationService.cs` — `SendMessageAsync` loads the conversation, adds the researcher message, and calls `SaveChangesAsync` before contacting the agent; it saves again after applying the agent result.
- `src/Certus.Domain/Research/Aggregates/ResearchConversation.cs` — `AddResearcherMessage` adds the child message and updates the conversation's `UpdatedAt`.
- `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchConversationRepository.cs` — `SaveChangesAsync` delegates to EF Core and wraps database update exceptions.
- `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationConfiguration.cs` — maps the conversation; no explicit row-version/concurrency-token mapping was found.
- `src/Certus.Dashboard/Components/Pages/ResearchConversationDetail.razor` — submits the message and surfaces operation failures in the page.
- `specs/003-agent-assisted-research-intake/spec.md` — FR-014 and FR-015 require retaining messages and visibly reporting persistence failures.

## Root Cause Hypothesis

EF Core reports this when an update or delete it expected to affect one row affects none. Opening the conversation in the UI establishes that it was available when loaded, and the reporter says they made no intervening database change; this makes an immediately missing record less likely, but does not establish its state at save time or rule out an application-side concurrent operation, wrong database targeting, trigger/provider row-count behavior, or another tracked entity. In the message-save path, adding a message also modifies the parent conversation's `UpdatedAt`, so EF may be updating the conversation row as part of the same save. No explicit concurrency token is configured, so the exception does not by itself prove a competing update. A failed first `SaveChangesAsync` does not commit its batched changes, explaining why the message is absent. If the exception instead occurs on the later save after agent processing, the first save should already have committed the researcher message, so the failing save stage matters. Confidence: medium for the failure mechanism, low for the specific underlying cause without the exception's stack and EF entry details.

## Proposed Remediation

**Preferred**: Treat this as a high-priority failure in the core conversation workflow. First identify which `SaveChangesAsync` fails and inspect the `DbUpdateConcurrencyException` entries (entity type, key, and state), then verify the affected row and connection/database at the time of saving. If the row was deleted or the app targets an unexpected database, correct that underlying cause and return a clear not-found/conflict result. If the row still exists, inspect generated SQL and any database triggers/provider configuration for unexpected affected-row reporting. Do not silently retry or suppress the exception; only add explicit concurrency handling if concurrent edits are an intended scenario.

**Files likely to change**:
- `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchConversationRepository.cs`
- `src/Certus.Application/Research/ResearchConversationService.cs`
- `src/Certus.Dashboard/Components/Pages/ResearchConversationDetail.razor`
- Related research conversation persistence and integration tests

**Tests to add or update**:
- Verify a missing/deleted conversation during message submission is reported as a conflict/not-found and does not report success.
- Verify the researcher message is persisted by the first save and clarify behavior if a later agent-result save fails.
- If concurrency tokens or explicit conflict handling are introduced, add an integration test for two updates based on the same conversation version.

## Risks & Considerations

- A retry without reloading/reconciling state could duplicate messages or overwrite newer conversation state.
- Adding a concurrency token would require a schema migration and a deliberate user-facing conflict behavior.
- The error may be environment-specific; confirm the configured database and whether the affected conversation row exists before changing persistence semantics.
- The conversation was opened through the UI and the reporter made no manual database changes before submitting; this does not exclude application-side concurrency or database behavior during the request.

## Open Questions

- [NEEDS CLARIFICATION: Which `SaveChangesAsync` call failed—the initial researcher-message save or the later agent-result save?]
- [NEEDS CLARIFICATION: What entity/key appears in `DbUpdateConcurrencyException.Entries`, and does that row exist in the application's configured database?]
- [NEEDS CLARIFICATION: Was the conversation open in another tab/session, or modified/deleted by another application process during submission?]
