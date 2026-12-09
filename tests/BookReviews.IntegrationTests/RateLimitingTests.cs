using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookReviews.Core.Books;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BookReviews.IntegrationTests;

public sealed class RateLimitingTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public RateLimitingTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("RateLimiting:SearchPerMinute", "2");
                builder.UseSetting("RateLimiting:ReviewsPerMinute", "1");
            })
            .CreateClient();

        _factory.BookCatalog.Books.Add(new Book("1342", "Pride and Prejudice", ["Austen, Jane"], ["en"], [], null));
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Searches_over_the_limit_are_refused_with_429()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/book/search?q=pride")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/book/search?q=pride")).StatusCode);

        var refused = await _client.GetAsync("/book/search?q=pride");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));

        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Too many requests", problem.GetProperty("title").GetString());

        Assert.Equal(2, _factory.BookCatalog.SearchCalls);
    }
}
