using System.Net;
using BookReviews.Core.Books;
using BookReviews.Infrastructure.OpenLibrary;

namespace BookReviews.UnitTests.OpenLibrary;

public sealed class OpenLibraryClientTests
{
    private const string Fields = "key,title,author_name,language,subject,cover_i";

    private const string BookJson = """
        {
          "key": "/works/OL85892W",
          "title": "Dracula",
          "author_name": ["Bram Stoker"],
          "language": ["eng", "ita"],
          "subject": ["Horror", "Vampires"],
          "cover_i": 12216503
        }
        """;

    [Fact]
    public async Task SearchAsync_maps_the_results_to_books()
    {
        var handler = StubHttpMessageHandler.Json($$"""{ "num_found": 1, "start": 0, "docs": [{{BookJson}}] }""");
        var client = CreateClient(handler);

        var result = await client.SearchAsync("dracula");

        Assert.Equal(1, result.Count);
        Assert.False(result.HasNextPage);
        var book = Assert.Single(result.Books);
        Assert.Equal("OL85892W", book.Id);
        Assert.Equal("Dracula", book.Title);
        Assert.Equal(["Bram Stoker"], book.Authors);
        Assert.Equal(["eng", "ita"], book.Languages);
        Assert.Equal(["Horror", "Vampires"], book.Subjects);
        Assert.Equal("https://covers.openlibrary.org/b/id/12216503-M.jpg", book.CoverUrl);
    }

    [Fact]
    public async Task GetByIdAsync_returns_the_book()
    {
        var handler = StubHttpMessageHandler.Json($$"""{ "num_found": 1, "start": 0, "docs": [{{BookJson}}] }""");
        var client = CreateClient(handler);

        var book = await client.GetByIdAsync("OL85892W");

        Assert.NotNull(book);
        Assert.Equal("Dracula", book.Title);
        Assert.Equal(
            $"https://openlibrary.test/search.json?q=key%3A%2Fworks%2FOL85892W&page=1&limit=1&fields={Fields}",
            Assert.Single(handler.RequestedUris).AbsoluteUri);
    }

    [Fact]
    public async Task GetByIdAsync_returns_null_when_the_book_does_not_exist()
    {
        var client = CreateClient(StubHttpMessageHandler.Json("""{ "num_found": 0, "start": 0, "docs": [] }"""));

        Assert.Null(await client.GetByIdAsync("OL999999999W"));
    }

    [Theory]
    [InlineData("1342")]
    [InlineData("OL12A")]
    [InlineData("ol85892w")]
    public async Task GetByIdAsync_returns_null_without_calling_the_api_for_ids_that_cannot_exist(string id)
    {
        var handler = StubHttpMessageHandler.Json($$"""{ "num_found": 1, "start": 0, "docs": [{{BookJson}}] }""");
        var client = CreateClient(handler);

        Assert.Null(await client.GetByIdAsync(id));
        Assert.Empty(handler.RequestedUris);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Failing_responses_are_reported_as_catalog_unavailable(HttpStatusCode statusCode)
    {
        var client = CreateClient(StubHttpMessageHandler.Status(statusCode));

        await Assert.ThrowsAsync<BookCatalogUnavailableException>(() => client.SearchAsync("dracula"));
        await Assert.ThrowsAsync<BookCatalogUnavailableException>(() => client.GetByIdAsync("OL85892W"));
    }

    private static OpenLibraryClient CreateClient(StubHttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://openlibrary.test/") });
}
