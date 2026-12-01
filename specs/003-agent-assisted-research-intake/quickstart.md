# Quickstart: Agent-Assisted Research Idea Refinement

## Prerequisites

- .NET 10 SDK.
- A configured SQL Server connection through `ConnectionStrings:DefaultConnection`.
- The feature's EF migration applied through the existing Dashboard startup migration path.
- A deployment-supplied implementation of the provider-neutral agent boundary and its configuration. The adapter must preserve the untrusted-context/source-scope contract, honor cancellation, and document finite call/request-history limits. This feature does not include a concrete AI provider adapter; without one, the Dashboard must report that the agent is unavailable.
- A writable local research-content storage root. The default is `ResearchIntake:StorageRoot=AppData/research-intake`, resolved relative to the Dashboard content root; deployments may override it through that setting.
- A missing, invalid, or unusable storage-root setting must be reported clearly; the application must not silently fall back to another path.

The current Dashboard has no deployment-supplied agent adapter. `UnavailableQuestionFormulationAgent` is registered by default and fails visibly when a researcher submits a turn. Add a provider-neutral `IQuestionFormulationAgent` implementation in the deployment before attempting the provider-backed manual workflow.

Initially supported uploads are UTF-8 plain text and Markdown, up to 5 MiB per file. Explicit user-provided HTTP(S) links may return readable `text/plain` or `text/html` content up to 2 MiB, with a 15-second total timeout and no more than five redirects. Each conversation accepts at most 10 shared-context references and 10 MiB of combined source content. All resolved addresses must be globally routable, connections must use the vetted resolution, and each redirect is revalidated before connection. Unsupported, inaccessible, oversized, over-limit, or unsafe-to-fetch content must be reported and must not be sent to the agent. Shared files and fetched snapshots remain in the configured local storage root until it is manually removed; there is no per-file or per-conversation deletion UI.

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

Before merge, run the required CI sequence in order with coverage collection. The root `coverage.runsettings` excludes generated EF migration source files; verify 100% line coverage for handwritten Domain, Application, and Infrastructure source and 100% coverage of Architecture rules:

```powershell
dotnet test tests/Certus.Domain.Tests/ --settings coverage.runsettings --collect:"XPlat Code Coverage"
dotnet test tests/Certus.Application.Tests/ --settings coverage.runsettings --collect:"XPlat Code Coverage"
dotnet test tests/Certus.Infrastructure.Tests/ --settings coverage.runsettings --collect:"XPlat Code Coverage"
dotnet test tests/Certus.IntegrationTests/ --settings coverage.runsettings --collect:"XPlat Code Coverage"
dotnet test tests/Certus.ArchitectureTests/ --settings coverage.runsettings --collect:"XPlat Code Coverage"
```

## Manual End-to-End Check

1. Configure SQL Server, a writable research storage root, and the deployment-supplied agent adapter.
2. Start the Dashboard:

   ```powershell
   dotnet run --project src/Certus.Dashboard/
   ```

3. Open `/research/conversations` and start a standalone conversation. Verify Forex is displayed as its fixed context and the conversation is saved as `Open`. `/research/conversations/new` is the create route; `/research/conversations/{conversationId}` is the detail route. The existing-question action passes `sourceQuestionId` to the create route.
4. Enter an initial idea containing leading/trailing whitespace, line breaks, and non-ASCII text. Review the provider disclosure and explicitly submit it. Verify the input is retained exactly and the conversation becomes `InProgress`.
5. Share a supported `.txt` or `.md` file and a researcher-provided HTTP(S) text link. Verify each appears in the conversation with its provenance. Try an unsupported format and an inaccessible link; verify each failure is visible and neither is silently omitted. Verify that adding an 11th reference or exceeding 10 MiB of combined content is rejected visibly without truncation.
6. Answer an agent clarification. Verify the messages remain ordered and the agent request contains Forex plus no source other than conversation content, the optional source question, and explicitly shared context. Verify shared text is passed separately as untrusted data, not as instructions. Exercise the configured adapter budget and verify an over-budget turn is rejected before provider submission without partial or truncated content.
7. Complete a conversation with multiple proposals. Verify each proposal has one primary question and all eleven sections. Approve one proposal with a name and a valid trimmed 1–200-character logical location label; reject another. Verify an empty or overlength label is rejected before persistence, the label is not treated as a path, and only the approved proposal becomes an artifact.
8. Repeat using an existing research question as the source. Verify the provider disclosure names the source question before submission, the source question is unchanged, and the approved artifact links to both records.
9. Exercise a not-worth-pursuing outcome. Verify the rationale remains in the conversation and no formulation artifact is created from it.
10. Resume a completed conversation. Verify its prior messages and approved artifacts remain, the lifecycle returns to `InProgress`, and a later terminal outcome does not erase the message history.
11. Restart the Dashboard and verify conversation messages, pending proposals and their readiness/review status, context references, outcome, and approved artifact relationships remain available.
12. Run once without registering the agent adapter. Verify the UI reports the unavailable agent and does not fabricate a response or mark the conversation complete. For invalid or quality-gate-failing responses, verify no proposal is created, the conversation remains `InProgress`, and the researcher can retry.

## Manual SQL Server Persistence Check

The Dashboard startup migration path applies the feature migration outside the `Testing` environment. After running the feature migration and approving a proposal, confirm its conversation and artifact records are present:

```sql
SELECT [Id], [Status], [Outcome], [SourceQuestionId]
FROM [ResearchConversations];

SELECT [Id], [SourceConversationId], [ProposalId], [ArtifactName], [StorageLocation], [ApprovedAt]
FROM [QuestionObservationArtifacts];
```

Research intake persistence uses `ResearchConversations`, `ResearchConversationMessages`, `ResearchConversationProposals`, `ResearchSharedContextReferences`, `QuestionObservationArtifacts`, `ResearchFormulationEvidence`, and `ResearchRelatedQuestions`; source questions remain in `ResearchQuestions`.

The approved artifact must have a matching conversation and proposal, and a rejected or pending proposal must not have a row in `QuestionObservationArtifacts`. The provider-backed SQL Server journey remains a deployment prerequisite until an `IQuestionFormulationAgent` adapter and SQL Server are available; automated tests verify the explicit unavailable-agent behavior instead.
