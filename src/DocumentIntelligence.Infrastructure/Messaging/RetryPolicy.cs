namespace DocumentIntelligence.Infrastructure.Messaging;

/// <summary>Retry decisions for a message whose handling threw (PRC-6).</summary>
internal static class RetryPolicy
{
    /// <summary>True when <paramref name="deliveryCount"/> (1 on the first delivery) is the last allowed attempt.</summary>
    public static bool IsLastAttempt(int deliveryCount, int maxAttempts) => deliveryCount >= Math.Max(1, maxAttempts);

    /// <summary>Exponential back-off: base, 2 × base, 4 × base, … capped at <paramref name="max"/>.</summary>
    public static TimeSpan Delay(int deliveryCount, TimeSpan @base, TimeSpan max)
    {
        var exponent = Math.Clamp(deliveryCount - 1, 0, 30);
        var delay = @base.TotalMilliseconds * Math.Pow(2, exponent);
        return TimeSpan.FromMilliseconds(Math.Min(delay, max.TotalMilliseconds));
    }
}
