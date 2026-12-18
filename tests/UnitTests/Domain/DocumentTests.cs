using DocumentIntelligence.Domain;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.UnitTests.Domain;

public sealed class DocumentTests
{
    private static DateTimeOffset Now { get; } = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    internal static Document NewDocument(Guid? categoryId = null) => Document.Upload(
        Guid.NewGuid(),
        "  Invoice 12/2026 ",
        "faktura.pdf",
        "application/pdf",
        1024,
        DocumentLanguage.Auto,
        ["finance", " Finance ", "", "2026"],
        categoryId,
        "user-1",
        Now);

    [Fact]
    public void Upload_creates_a_queued_document_with_trimmed_title_and_distinct_tags()
    {
        var document = NewDocument();

        Assert.Equal(DocumentStatus.Queued, document.Status);
        Assert.Equal("Invoice 12/2026", document.Title);
        Assert.Equal(["finance", "2026"], document.Tags);
        Assert.Null(document.CategoryId);
        Assert.Null(document.FailureReason);
        Assert.Equal(0, document.PageCount);
        Assert.False(document.IsDeleted);
    }

    [Fact]
    public void Upload_with_a_category_marks_it_as_chosen_by_the_user()
    {
        var categoryId = Guid.NewGuid();

        var document = NewDocument(categoryId);

        Assert.Equal(categoryId, document.CategoryId);
        Assert.Equal(CategorySource.User, document.CategorySource);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Upload_requires_a_title(string title)
    {
        Assert.Throws<ArgumentException>(() => Document.Upload(
            Guid.NewGuid(), title, "a.pdf", "application/pdf", 1, DocumentLanguage.Auto, [], null, "user-1", Now));
    }

    [Fact]
    public void Upload_rejects_an_overlong_title()
    {
        Assert.Throws<ArgumentException>(() => Document.Upload(
            Guid.NewGuid(), new string('x', Document.MaxTitleLength + 1), "a.pdf", "application/pdf", 1,
            DocumentLanguage.Auto, [], null, "user-1", Now));
    }

    [Fact]
    public void Happy_path_moves_queued_to_processing_to_completed_with_numbered_pages()
    {
        var document = NewDocument();

        document.StartProcessing(Guid.NewGuid(), Now);
        Assert.Equal(DocumentStatus.Processing, document.Status);

        document.Complete(["Termin płatności", "Żółw"], Now.AddMinutes(1));

        Assert.Equal(DocumentStatus.Completed, document.Status);
        Assert.Equal([1, 2], document.Pages.Select(p => p.PageNumber));
        Assert.Equal("Termin płatności", document.Pages[0].Text);
        Assert.Equal(Now.AddMinutes(1), document.ProcessedAt);
    }

    [Fact]
    public void Failing_records_the_reason_and_no_pages()
    {
        var document = NewDocument();
        document.StartProcessing(Guid.NewGuid(), Now);

        document.Fail(FailureReason.Unreadable, Now);

        Assert.Equal(DocumentStatus.Failed, document.Status);
        Assert.Equal(FailureReason.Unreadable, document.FailureReason);
        Assert.Empty(document.Pages);
    }

    [Fact]
    public void Starting_again_while_processing_is_allowed_for_redelivered_messages()
    {
        var document = NewDocument();
        document.StartProcessing(Guid.NewGuid(), Now);

        document.StartProcessing(Guid.NewGuid(), Now.AddMinutes(5));

        Assert.Equal(DocumentStatus.Processing, document.Status);
        Assert.Equal(Now.AddMinutes(5), document.ProcessingStartedAt);
    }

    [Fact]
    public void A_newer_attempt_takes_over_a_processing_document()
    {
        var document = NewDocument();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        document.StartProcessing(first, Now);

        document.StartProcessing(second, Now.AddMinutes(5));

        Assert.False(document.IsProcessingAttempt(first));
        Assert.True(document.IsProcessingAttempt(second));
    }

    [Fact]
    public void Finishing_or_reprocessing_releases_the_attempt()
    {
        var document = NewDocument();
        var attempt = Guid.NewGuid();
        document.StartProcessing(attempt, Now);

        document.Complete(["x"], Now);

        Assert.Null(document.ProcessingAttemptId);
        Assert.False(document.IsProcessingAttempt(attempt));
        Assert.Throws<ArgumentException>(() => NewDocument().StartProcessing(Guid.Empty, Now));
    }

    [Fact]
    public void Cannot_complete_or_fail_a_queued_document()
    {
        var document = NewDocument();

        Assert.Throws<DomainException>(() => document.Complete(["x"], Now));
        Assert.Throws<DomainException>(() => document.Fail(FailureReason.ProcessingError, Now));
    }

    [Fact]
    public void Cannot_start_processing_a_completed_or_failed_document_without_reprocessing()
    {
        var completed = NewDocument();
        completed.StartProcessing(Guid.NewGuid(), Now);
        completed.Complete(["x"], Now);

        var failed = NewDocument();
        failed.StartProcessing(Guid.NewGuid(), Now);
        failed.Fail(FailureReason.TooLarge, Now);

        Assert.Throws<DomainException>(() => completed.StartProcessing(Guid.NewGuid(), Now));
        Assert.Throws<DomainException>(() => failed.StartProcessing(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Cannot_reprocess_a_queued_or_processing_document()
    {
        var document = NewDocument();
        Assert.Throws<DomainException>(document.Reprocess);

        document.StartProcessing(Guid.NewGuid(), Now);
        Assert.Throws<DomainException>(document.Reprocess);
    }

    [Fact]
    public void Reprocessing_a_failed_document_queues_it_and_clears_the_reason()
    {
        var document = NewDocument();
        document.StartProcessing(Guid.NewGuid(), Now);
        document.Fail(FailureReason.Unreadable, Now);

        document.Reprocess();

        Assert.Equal(DocumentStatus.Queued, document.Status);
        Assert.Null(document.FailureReason);
        Assert.Null(document.ProcessedAt);
    }

    [Fact]
    public void Completing_again_after_reprocessing_replaces_the_pages()
    {
        var document = NewDocument();
        document.StartProcessing(Guid.NewGuid(), Now);
        document.Complete(["one", "two", "three"], Now);

        document.Reprocess();
        document.StartProcessing(Guid.NewGuid(), Now);
        document.Complete(["only"], Now);

        var page = Assert.Single(document.Pages);
        Assert.Equal(1, page.PageNumber);
        Assert.Equal("only", page.Text);
    }

    [Fact]
    public void Automatic_category_is_applied_with_its_confidence()
    {
        var document = NewDocument();
        var categoryId = Guid.NewGuid();

        var applied = document.ApplyAutomaticCategory(categoryId, 0.8);

        Assert.True(applied);
        Assert.Equal(categoryId, document.CategoryId);
        Assert.Equal(CategorySource.Automatic, document.CategorySource);
        Assert.Equal(0.8, document.CategoryConfidence);
    }

    [Fact]
    public void Automatic_category_never_overwrites_a_user_choice()
    {
        var userCategory = Guid.NewGuid();
        var document = NewDocument(userCategory);

        var applied = document.ApplyAutomaticCategory(Guid.NewGuid(), 0.99);

        Assert.False(applied);
        Assert.Equal(userCategory, document.CategoryId);
        Assert.Equal(CategorySource.User, document.CategorySource);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void Automatic_category_confidence_must_be_between_zero_and_one(double confidence)
    {
        var document = NewDocument();

        Assert.Throws<ArgumentOutOfRangeException>(() => document.ApplyAutomaticCategory(Guid.NewGuid(), confidence));
    }

    [Fact]
    public void Delete_and_restore_toggle_the_soft_delete_flag()
    {
        var document = NewDocument();

        document.Delete(Now);
        Assert.True(document.IsDeleted);
        Assert.Equal(Now, document.DeletedAt);

        document.Restore();
        Assert.False(document.IsDeleted);
        Assert.Null(document.DeletedAt);
    }

    [Fact]
    public void Rename_trims_the_new_title()
    {
        var document = NewDocument();

        document.Rename("  Umowa najmu ");

        Assert.Equal("Umowa najmu", document.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_requires_a_title(string title)
    {
        var document = NewDocument();

        Assert.Throws<ArgumentException>(() => document.Rename(title));
        Assert.Equal("Invoice 12/2026", document.Title);
    }

    [Fact]
    public void Change_tags_replaces_them_and_drops_blank_and_duplicate_tags()
    {
        var document = NewDocument();

        document.ChangeTags(["legal", " LEGAL", " ", "2027"]);

        Assert.Equal(["legal", "2027"], document.Tags);
    }
}
