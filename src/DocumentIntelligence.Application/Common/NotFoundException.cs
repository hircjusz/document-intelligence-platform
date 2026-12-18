namespace DocumentIntelligence.Application.Common;

/// <summary>The requested resource does not exist (or is soft-deleted). The API answers 404.</summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException()
    {
    }

    public NotFoundException(string message)
        : base(message)
    {
    }

    public NotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public static NotFoundException Document(Guid id) => new($"Document {id} was not found.");

    public static NotFoundException Category(Guid id) => new($"Category {id} was not found.");
}
