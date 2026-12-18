using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.UnitTests.Application.Processing;

public sealed class FailStuckDocumentsTests
{
    private readonly ProcessingFakes _fakes = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_document_processing_for_too_long_is_failed()
    {
        var document = _fakes.AddQueued();
        document.StartProcessing(Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(-2));
        _fakes.StuckIds.Add(document.Id);

        var failed = await Sweep().ExecuteAsync(Cancellation);

        Assert.Equal(1, failed);
        Assert.Equal(DocumentStatus.Failed, document.Status);
        Assert.Equal(FailureReason.ProcessingError, document.FailureReason);
    }

    [Fact]
    public async Task A_document_restarted_meanwhile_is_left_alone()
    {
        var document = _fakes.AddQueued();
        document.StartProcessing(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fakes.StuckIds.Add(document.Id);

        var failed = await Sweep().ExecuteAsync(Cancellation);

        Assert.Equal(0, failed);
        Assert.Equal(DocumentStatus.Processing, document.Status);
    }

    [Fact]
    public async Task A_conflict_with_a_worker_is_skipped()
    {
        var document = _fakes.AddQueued();
        document.StartProcessing(Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(-2));
        _fakes.StuckIds.Add(document.Id);
        _fakes.SaveFailures.Enqueue(new ConcurrencyConflictException());

        var failed = await Sweep().ExecuteAsync(Cancellation);

        Assert.Equal(0, failed);
    }

    private FailStuckDocuments Sweep() =>
        new(_fakes, _fakes, Options.Create(new ProcessingOptions { StuckAfter = TimeSpan.FromHours(1) }), TimeProvider.System);
}
