namespace DocumentIntelligence.Application.Common;

/// <summary>Calls a service while a user waits.</summary>
internal static class ExternalCall
{
    /// <summary>
    /// The clients retry for minutes, which suits background work but not a waiting user. A failure or
    /// timeout becomes a <see cref="ServiceUnavailableException"/> with <paramref name="message"/>;
    /// a <see cref="RequestValidationException"/> passes through, because trying again does not help.
    /// </summary>
    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> call, TimeSpan limit, string message, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limit);
        try
        {
            return await call(timeout.Token);
        }
        catch (Exception e) when (e is not RequestValidationException && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(message, e);
        }
    }
}
