# Bug Fix: Research conversation message is not saved

- **Slug**: conversation-message-save
- **Fixed**: 2026-12-01
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

EF Core treated a newly added `ResearchConversationMessage` on an already tracked conversation as `Modified`, because its client-assigned GUID key was still configured by convention as database-generated. EF then issued an update for a message row that did not exist. Configuring the message key as client-generated fixes persistence; failures now also identify the save stage and affected entity/key.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/Certus.Infrastructure/Persistence/Configurations/Research/ResearchConversationMessageConfiguration.cs` | modified | Marked the message GUID key `ValueGeneratedNever()` so new child messages are inserted. |
| `src/Certus.Infrastructure/Migrations/CertusDbContextModelSnapshot.cs` | modified | Synced the model snapshot; no database schema change or migration is required. |
| `src/Certus.Infrastructure/Persistence/Repositories/Research/ResearchConversationRepository.cs` | modified | Include EF's failed entity type, key, and state in concurrency persistence errors. |
| `src/Certus.Application/Research/ResearchConversationService.cs` | modified | Distinguish failures saving the researcher message from failures saving the agent response. |
| `tests/Certus.Infrastructure.Tests/Persistence/Research/ResearchConversationRepositoryTests.cs` | modified | Added tracked-conversation message persistence regression coverage and verifies concurrency diagnostics. |
| `tests/Certus.Application.Tests/Research/ResearchConversationServiceTests.cs` | modified | Verifies the two send-flow persistence stages are reported distinctly. |

## Diff Highlights

- Before the configuration change, the new-message regression test reproduced the exception with `ResearchConversationMessage` in `Modified` state.
- `ValueGeneratedNever()` tells EF that the message ID is assigned by the application; a newly attached message is therefore inserted instead of being updated as if its row already existed.

## Tests Added or Updated

- `ResearchConversationRepository_TrackedConversation_Should_PersistNewMessage` — verifies a new message can be added and reloaded after loading an existing conversation.
- `ResearchConversationRepository_ConcurrencyFailure_Should_IdentifyFailedEntry` — verifies a true stale-message update reports the entity, key, and state.
- `ResearchConversationService_SendMessagePersistenceFailure_Should_IdentifyResearcherMessageSaveStage` — verifies the initial save failure is identified and the agent is not called.
- `ResearchConversationService_AgentResponsePersistenceFailure_Should_IdentifyAgentSaveStage` — verifies a later save failure is identified separately.

## Local Verification

- `dotnet test .\tests\Certus.Application.Tests\Certus.Application.Tests.csproj --filter "FullyQualifiedName~ResearchConversationService"` → passed, 25 tests.
- `dotnet test .\tests\Certus.Infrastructure.Tests\Certus.Infrastructure.Tests.csproj --filter "FullyQualifiedName~ResearchConversationRepository"` → passed, 6 tests.
- `dotnet test .\tests\Certus.IntegrationTests\Certus.IntegrationTests.csproj --filter "FullyQualifiedName~ResearchConversationIntegration"` → passed, 2 tests.
- Before applying the key configuration fix, the tracked-conversation regression test failed with the reported affected-row error and identified the failed entry as `ResearchConversationMessage` in `Modified` state.
- The tests use SQLite; the user's SQL Server instance was not exercised.

## Deviations from Assessment

The assessment's leading hypothesis was that the conversation row might be unavailable. The failed EF entry instead identified the newly added message: its assigned GUID key was interpreted as database-generated, causing EF to attempt an update. This finding came from the assessment's recommended inspection of failed EF entries; the implementation adds the targeted key configuration along with the requested diagnostics.

## Follow-ups

- Retry message submission against the running SQL Server application after deploying the change.
- `/speckit-bug-test slug=conversation-message-save`
