using FluentAssertions;

namespace Certus.ComponentTests;

public class SimpleComponentTests : BunitTestContext
{
    [Fact]
    public void BunitContext_Should_Be_Created_Successfully()
    {
        Services.Should().NotBeNull();
    }
}
