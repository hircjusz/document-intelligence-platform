namespace DocumentIntelligence.Application.Common;

/// <summary>A feature is switched off or its service does not answer; the rest works. The API answers 503.</summary>
public sealed class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException()
    {
    }

    public ServiceUnavailableException(string message)
        : base(message)
    {
    }

    public ServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
