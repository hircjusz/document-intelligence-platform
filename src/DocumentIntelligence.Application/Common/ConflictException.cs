namespace DocumentIntelligence.Application.Common;

/// <summary>The request conflicts with the current state, for example a duplicate name. The API answers 409.</summary>
public sealed class ConflictException : Exception
{
    public ConflictException()
    {
    }

    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
