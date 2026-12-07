using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Import;

public sealed record RecoveryDecision(OperationState State, bool ShouldRetry, string? ConflictCause);

public static class OperationRecovery
{
    public static RecoveryDecision Resolve(
        OperationState state,
        bool liveValueMatchesIntent,
        bool liveValueIsEmpty)
    {
        if (state == OperationState.Completed)
        {
            return new(OperationState.Completed, false, null);
        }
        if (liveValueMatchesIntent)
        {
            return new(OperationState.Completed, false, null);
        }
        if (liveValueIsEmpty)
        {
            return new(OperationState.Pending, true, null);
        }
        return new(OperationState.Conflict, false, "Live GitHub value differs from YAML intent and may be manual.");
    }
}
