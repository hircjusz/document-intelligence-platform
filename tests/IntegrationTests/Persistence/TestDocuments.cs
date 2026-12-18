using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.IntegrationTests.Persistence;

internal static class TestDocuments
{
    public static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    public static Document Queued(string title = "Test document") => Document.Upload(
        Guid.NewGuid(),
        title,
        "test.pdf",
        "application/pdf",
        2048,
        DocumentLanguage.Polish,
        ["test"],
        categoryId: null,
        "integration-test",
        Now);

    public static Document Completed(params string[] pageTexts)
    {
        var document = Queued();
        document.StartProcessing(Now);
        document.Complete(pageTexts, Now);
        return document;
    }
}
