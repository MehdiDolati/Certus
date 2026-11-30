namespace Certus.Application.Research.Exceptions;

public sealed class ResearchConversationPersistenceException : Exception
{
    public ResearchConversationPersistenceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
