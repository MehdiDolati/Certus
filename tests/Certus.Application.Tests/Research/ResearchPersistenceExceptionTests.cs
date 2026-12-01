using Certus.Application.Research.Exceptions;
using FluentAssertions;

namespace Certus.Application.Tests.Research;

public class ResearchPersistenceExceptionTests
{
    [Fact]
    public void ResearchConversationPersistenceException_Should_PreserveOperationFailure()
    {
        var innerException = new InvalidOperationException("The database write failed.");

        var exception = new ResearchConversationPersistenceException(
            "The conversation could not be saved.",
            innerException);

        exception.Message.Should().Be("The conversation could not be saved.");
        exception.InnerException.Should().BeSameAs(innerException);
    }

    [Fact]
    public void QuestionObservationArtifactPersistenceException_Should_PreserveOperationFailure()
    {
        var innerException = new InvalidOperationException("The artifact write failed.");

        var exception = new QuestionObservationArtifactPersistenceException(
            "The artifact could not be saved.",
            innerException);

        exception.Message.Should().Be("The artifact could not be saved.");
        exception.InnerException.Should().BeSameAs(innerException);
    }
}
