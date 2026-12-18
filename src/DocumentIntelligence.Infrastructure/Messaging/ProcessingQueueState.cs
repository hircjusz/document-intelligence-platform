namespace DocumentIntelligence.Infrastructure.Messaging;

/// <summary>Whether <see cref="ProcessingQueueConsumer"/> is receiving messages; read by the readiness check.</summary>
internal sealed class ProcessingQueueState
{
    private volatile bool _receiving;

    public bool IsReceiving => _receiving;

    public void Started() => _receiving = true;

    public void Stopped() => _receiving = false;
}
