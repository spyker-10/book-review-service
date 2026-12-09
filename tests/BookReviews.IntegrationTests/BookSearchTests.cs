using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookReviews.Core.Books;
using BookReviews.Tests.Shared;

namespace BookReviews.IntegrationTests;

public sealed class BookSearchTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public BookSearchTests()
    {
        _client = _factory.CreateClient();
        _factory.BookCatalog.Books.Add(new Book(
            "1342",
            "Pride and Prejudice",
            ["Austen, Jane"],
            ["en"],
            ["Love stories"],
            "https://example.test/cover.jpg"));
        _factory.BookCatalog.Books.Add(new Book("84", "Frankenstein", ["Shelley, Mary"], ["en"], [], null));
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Search_returns_the_matching_books()
    {
        var response = await _client.GetAsync("/book/search?q=pride");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("count").GetInt32());
        Assert.Equal(1, body.GetProperty("page").GetInt32());
        Assert.False(body.GetProperty("hasNextPage").GetBoolean());

        var book = Assert.Single(body.GetProperty("results").EnumerateArray());
        Assert.Equal("1342", book.GetProperty("id").GetString());
        Assert.Equal("Pride and Prejudice", book.GetProperty("title").GetString());
        Assert.Equal("Austen, Jane", book.GetProperty("authors")[0].GetString());
        Assert.Equal("en", book.GetProperty("languages")[0].GetString());
        Assert.Equal("https://example.test/cover.jpg", book.GetProperty("coverUrl").GetString());
    }

    [Theory]
    [InlineData("/book/search")]
    [InlineData("/book/search?q=")]
    public async Task Search_without_keywords_is_a_bad_request(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(_factory.BookCatalog.LastQuery);
    }
}
