# Quickstart: Agent-Assisted Research Idea Refinement

## Prerequisites

- .NET 10 SDK.
- A configured SQL Server connection through `ConnectionStrings:DefaultConnection`.
- The feature's EF migration applied through the existing Dashboard startup migration path.
- A deployment-supplied implementation of the provider-neutral agent boundary and its configuration. This feature does not include a concrete AI provider adapter; without one, the Dashboard must report that the agent is unavailable.
- A writable local research-content storage root. The default is `AppData/research-intake` under the Dashboard content root; deployments may override it through the feature's storage-root setting.

Initially supported uploads are UTF-8 plain text and Markdown, up to 5 MiB per file. Explicit user-provided HTTP(S) links may return readable `text/plain` or `text/html` content up to 2 MiB, with a 15-second total timeout and no more than five redirects. Unsupported, inaccessible, oversized, or unsafe-to-fetch content must be reported and must not be sent to the agent. Shared files and fetched snapshots remain in the configured local storage root until it is manually removed; there is no per-file or per-conversation deletion UI.

## Automated Validation

Run focused tests during implementation:

```powershell
dotnet test tests/Certus.Domain.Tests/ --filter "FullyQualifiedName~ResearchConversation|FullyQualifiedName~QuestionObservationArtifact"
dotnet test tests/Certus.Application.Tests/ --filter "FullyQualifiedName~Research"
dotnet test tests/Certus.Infrastructure.Tests/ --filter "FullyQualifiedName~Research"
dotnet test tests/Certus.IntegrationTests/ --filter "FullyQualifiedName~ResearchConversation"
dotnet test tests/Certus.ComponentTests/ --filter "FullyQualifiedName~ResearchConversation"
dotnet test tests/Certus.ArchitectureTests/ --filter "FullyQualifiedName~Research"
```

Use a deterministic fake agent in tests. No automated test should call a live provider or depend on external URLs.

Before merge, run the required CI sequence:

```powershell
dotnet test tests/Certus.Domain.Tests/
dotnet test tests/Certus.Application.Tests/
dotnet test tests/Certus.Infrastructure.Tests/
dotnet test tests/Certus.IntegrationTests/
dotnet test tests/Certus.ArchitectureTests/
```

## Manual End-to-End Check

1. Configure SQL Server, a writable research storage root, and the deployment-supplied agent adapter.
2. Start the Dashboard:

   ```powershell
   dotnet run --project src/Certus.Dashboard/
   ```

3. Start a standalone research conversation and verify it is saved as `Open`.
4. Enter an initial idea containing leading/trailing whitespace, line breaks, and non-ASCII text. Review the provider disclosure and explicitly submit it. Verify the input is retained exactly and the conversation becomes `InProgress`.
5. Share a supported `.txt` or `.md` file and a researcher-provided HTTP(S) text link. Verify each appears in the conversation with its provenance. Try an unsupported format and an inaccessible link; verify each failure is visible and neither is silently omitted.
6. Answer an agent clarification. Verify the messages remain ordered and the agent uses no source other than conversation content, the optional source question, and explicitly shared context.
7. Complete a conversation with multiple proposals. Verify each proposal has one primary question and all eleven sections. Approve one proposal with a name and location; reject another. Verify only the approved proposal becomes an artifact.
8. Repeat using an existing research question as the source. Verify the source question is unchanged and the approved artifact links to both records.
9. Exercise a not-worth-pursuing outcome. Verify the rationale remains in the conversation and no formulation artifact is created from it.
10. Resume a completed conversation. Verify its prior messages and approved artifacts remain, the lifecycle returns to `InProgress`, and a later terminal outcome does not erase the message history.
11. Restart the Dashboard and verify conversation messages, context references, outcome, and approved artifact relationships remain available.
12. Run once without registering the agent adapter. Verify the UI reports the unavailable agent and does not fabricate a response or mark the conversation complete.

## Manual SQL Server Persistence Check

After running the feature migration and approving a proposal, confirm its conversation and artifact records are present:

```sql
SELECT [Id], [Status], [Outcome], [SourceQuestionId]
FROM [ResearchConversations];

SELECT [Id], [SourceConversationId], [ProposalId], [ArtifactName], [StorageLocation], [ApprovedAt]
FROM [QuestionObservationArtifacts];
```

The approved artifact must have a matching conversation and proposal, and a rejected or pending proposal must not have a row in `QuestionObservationArtifacts`.
