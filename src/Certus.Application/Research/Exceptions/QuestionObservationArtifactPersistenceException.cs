namespace Certus.Application.Research.Exceptions;

public sealed class QuestionObservationArtifactPersistenceException : Exception
{
    public QuestionObservationArtifactPersistenceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
