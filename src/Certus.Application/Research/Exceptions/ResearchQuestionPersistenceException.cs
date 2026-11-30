namespace Certus.Application.Research.Exceptions;

public sealed class ResearchQuestionPersistenceException : Exception
{
    public ResearchQuestionPersistenceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
