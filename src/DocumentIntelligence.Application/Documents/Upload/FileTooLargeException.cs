namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>Thrown by <see cref="UploadContentStream"/> when the file exceeds the size limit.</summary>
public sealed class FileTooLargeException : IOException
{
    public FileTooLargeException()
    {
    }

    public FileTooLargeException(string message)
        : base(message)
    {
    }

    public FileTooLargeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
