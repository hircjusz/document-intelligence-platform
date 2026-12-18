using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.IntegrationTests.Persistence;

internal static class TestDocuments
{
    public static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    public static Document Queued(string title = "Test document", DateTimeOffset? uploadedAt = null) => Document.Upload(
        Guid.NewGuid(),
        title,
        "test.pdf",
        "application/pdf",
        2048,
        DocumentLanguage.Polish,
        ["test"],
        categoryId: null,
        "integration-test",
        uploadedAt ?? Now);

    public static Document Completed(params string[] pageTexts)
    {
        var document = Queued();
        document.StartProcessing(Guid.NewGuid(), Now);
        document.Complete(pageTexts, Now);
        return document;
    }

    public static Document Completed(string title, Guid? categoryId, DateTimeOffset uploadedAt, params string[] pageTexts)
    {
        var document = Queued(title, uploadedAt);
        document.StartProcessing(Guid.NewGuid(), uploadedAt);
        document.Complete(pageTexts, uploadedAt);
        if (categoryId is { } id)
        {
            document.ApplyAutomaticCategory(id, 0.8);
        }

        return document;
    }

    public static Document Failed(string title, FailureReason reason)
    {
        var document = Queued(title);
        document.StartProcessing(Guid.NewGuid(), Now);
        document.Fail(reason, Now);
        return document;
    }
}
