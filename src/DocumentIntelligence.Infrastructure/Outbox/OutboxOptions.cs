namespace DocumentIntelligence.Infrastructure.Outbox;

/// <summary>Configuration section <c>Outbox</c>.</summary>
public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    /// <summary>Turns the dispatcher off, for example in tests that replace the adapters.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How often unsent messages are checked when nothing wakes the dispatcher earlier.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    public int BatchSize { get; set; } = 20;
}
