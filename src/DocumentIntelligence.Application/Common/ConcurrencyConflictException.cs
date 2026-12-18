namespace DocumentIntelligence.Application.Common;

/// <summary>
/// Another request or worker changed the same data after it was read (optimistic concurrency).
/// The unit of work has discarded its pending changes; read the data again before retrying.
/// The API answers 409, like any other <see cref="ConflictException"/>.
/// </summary>
public sealed class ConcurrencyConflictException : ConflictException
{
    public ConcurrencyConflictException()
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
