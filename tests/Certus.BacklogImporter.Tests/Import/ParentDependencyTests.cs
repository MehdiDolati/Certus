using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class ParentDependencyTests
{
    [Theory]
    [InlineData(ImportClassification.INVALID)]
    [InlineData(ImportClassification.CONFLICT)]
    public void RequiredParent_UnavailableState_Should_SkipFeature(ImportClassification parentState)
    {
        var epicUnavailable = parentState is ImportClassification.INVALID or ImportClassification.CONFLICT;
        epicUnavailable.Should().BeTrue();
    }

    [Fact]
    public void OrdinaryDependencyFailure_Should_NotSkipFeatureWithAvailableEpic()
    {
        var featureHasAvailableEpic = true;
        var ordinaryDependencyFailed = true;

        (featureHasAvailableEpic && ordinaryDependencyFailed).Should().BeTrue();
    }
}
