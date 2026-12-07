using Certus.BacklogImporter.Import;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class OperationRecoveryTests
{
    [Fact]
    public void Resolve_Completed_Should_NotRetry()
    {
        var result = OperationRecovery.Resolve(OperationState.Completed, false, true);
        result.ShouldRetry.Should().BeFalse();
    }

    [Fact]
    public void Resolve_LiveMatchesIntent_Should_CompleteWithoutRetry()
    {
        var result = OperationRecovery.Resolve(OperationState.Pending, true, false);
        result.State.Should().Be(OperationState.Completed);
        result.ShouldRetry.Should().BeFalse();
    }

    [Fact]
    public void Resolve_LiveEmpty_Should_Retry()
    {
        var result = OperationRecovery.Resolve(OperationState.Pending, false, true);
        result.State.Should().Be(OperationState.Pending);
        result.ShouldRetry.Should().BeTrue();
    }

    [Fact]
    public void Resolve_LiveDifferent_Should_Conflict()
    {
        var result = OperationRecovery.Resolve(OperationState.Pending, false, false);
        result.State.Should().Be(OperationState.Conflict);
        result.ShouldRetry.Should().BeFalse();
    }
}
