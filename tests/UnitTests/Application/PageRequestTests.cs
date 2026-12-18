using DocumentIntelligence.Application.Common;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class PageRequestTests
{
    [Fact]
    public void Defaults_to_the_first_page()
    {
        var paging = PageRequest.Create(null, null);

        Assert.Equal(1, paging.Page);
        Assert.Equal(PageRequest.DefaultPageSize, paging.PageSize);
        Assert.Equal(0, paging.Skip);
    }

    [Fact]
    public void Skip_counts_the_rows_of_earlier_pages()
    {
        Assert.Equal(40, PageRequest.Create(3, 20).Skip);
    }

    [Theory]
    [InlineData(0, 10, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, PageRequest.MaxPageSize + 1, "pageSize")]
    public void Out_of_range_values_are_rejected(int page, int pageSize, string field)
    {
        var exception = Assert.Throws<RequestValidationException>(() => PageRequest.Create(page, pageSize));

        Assert.True(exception.Errors.ContainsKey(field));
    }
}
