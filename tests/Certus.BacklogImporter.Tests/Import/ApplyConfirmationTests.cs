using Certus.BacklogImporter.Import;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class ApplyConfirmationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("y")]
    [InlineData("confirm")]
    [InlineData("no")]
    public void IsAffirmativeResponse_UnrecognizedResponse_Should_ReturnFalse(string? response)
    {
        ApplyCommand.IsAffirmativeResponse(response).Should().BeFalse();
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("YES")]
    [InlineData(" Yes ")]
    [InlineData(" yes")]
    public void IsAffirmativeResponse_DocumentedAffirmative_Should_ReturnTrue(string response)
    {
        ApplyCommand.IsAffirmativeResponse(response).Should().BeTrue();
    }
}
