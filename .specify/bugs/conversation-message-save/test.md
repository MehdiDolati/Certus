# Bug Verification: Research conversation message is not saved

- **Slug**: conversation-message-save
- **Tested**: 2026-12-01
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The automated reproduction of loading an existing conversation, adding a new researcher message, and saving it passes after the fix. The user also retried the UI flow and reported that saving completed without errors.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) | `dotnet test .\tests\Certus.Infrastructure.Tests\Certus.Infrastructure.Tests.csproj --filter "FullyQualifiedName~ResearchConversationRepository_TrackedConversation_Should_PersistNewMessage"` | pass | Confirms a new message is inserted after loading an existing conversation. SQLite test database. |
| New / updated tests | `dotnet test .\tests\Certus.Application.Tests\Certus.Application.Tests.csproj --filter "FullyQualifiedName~ResearchConversationService"` | pass | 25 passed, 0 failed. |
| New / updated tests | `dotnet test .\tests\Certus.Infrastructure.Tests\Certus.Infrastructure.Tests.csproj --filter "FullyQualifiedName~ResearchConversationRepository"` | pass | 6 passed, 0 failed. |
| Regression suite | `dotnet test .\tests\Certus.IntegrationTests\Certus.IntegrationTests.csproj --filter "FullyQualifiedName~ResearchConversationIntegration"` | pass | 2 passed, 0 failed. |
| Live UI reproduction | User opened the conversation and submitted a message in the UI | pass | User reports the save completed with no errors; this interaction was not independently observed. |
| E2E suite | Not run | skipped | The E2E project has no research-conversation submission test; the persistence regression is covered at the repository/integration level. |
| Lint / type-check | Not run separately | skipped | No separate linter was run. The test commands built the affected projects successfully. |

## Output Excerpts

- Repository reproduction: `Passed! - Failed: 0, Passed: 1, Skipped: 0`.
- Application service tests: `Passed! - Failed: 0, Passed: 25, Skipped: 0`.
- Repository tests: `Passed! - Failed: 0, Passed: 6, Skipped: 0`.
- Conversation integration tests: `Passed! - Failed: 0, Passed: 2, Skipped: 0`.
- Before the fix, the automated reproduction failed with the reported affected-row error; EF identified `ResearchConversationMessage` in `Modified` state.

## Residual Risks

- Automated tests use SQLite; the live UI result is based on the user's report and was not independently observed.
- The E2E suite still does not automate research conversation message submission; the live UI behavior was confirmed manually by the user.
- The integration build emitted existing nullable-reference and MudBlazor analyzer warnings outside the changed files.

## Recommendation

Close the bug. The regression test reproduces and prevents the EF tracking failure, the related automated suites pass, and the user confirmed the original UI flow now saves without errors.
