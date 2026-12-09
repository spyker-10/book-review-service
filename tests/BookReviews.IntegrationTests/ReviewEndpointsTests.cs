using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BookReviews.Core.Books;
using BookReviews.Core.Reviews;

namespace BookReviews.IntegrationTests;

public sealed class ReviewEndpointsTests : IDisposable
{
    private static readonly Book PrideAndPrejudice = new(
        "1342",
        "Pride and Prejudice",
        ["Austen, Jane"],
        ["en"],
        ["Love stories"],
        "https://example.test/cover.jpg");

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ReviewEndpointsTests()
    {
        _client = _factory.CreateClient();
        _factory.BookCatalog.Books.Add(PrideAndPrejudice);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Post_accepts_the_review_as_pending_and_returns_its_reference()
    {
        var response = await _client.PostAsJsonAsync("/review", new { id = "1342", review = "  A classic.  ", score = 9 });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal("pending", body.GetProperty("status").GetString());
        Assert.Equal("1342", body.GetProperty("bookId").GetString());
        Assert.Equal("A classic.", body.GetProperty("review").GetString());
        Assert.Equal(9, body.GetProperty("score").GetInt32());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("book").ValueKind);
        Assert.Equal($"/review/{id}", response.Headers.Location?.AbsolutePath);

        var stored = await _factory.Reviews.GetAsync(id);
        Assert.NotNull(stored);
        Assert.Equal(ReviewStatus.Pending, stored.Status);
    }

    [Theory]
    [InlineData("""{ "review": "A classic.", "score": 9 }""", "id")]
    [InlineData("""{ "id": "1342", "review": "   ", "score": 9 }""", "review")]
    [InlineData("""{ "id": "1342", "review": "A classic.", "score": 11 }""", "score")]
    public async Task Post_with_invalid_data_is_a_bad_request_naming_the_field(string json, string field)
    {
        var response = await PostJsonAsync("/review", json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
        Assert.Equal(0, _factory.Reviews.Count);
    }

    [Fact]
    public async Task Post_for_a_book_missing_from_the_catalog_is_unprocessable()
    {
        var response = await _client.PostAsJsonAsync("/review", new { id = "999", review = "A classic.", score = 9 });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("id", out _));
        Assert.Equal(0, _factory.Reviews.Count);
    }

    [Fact]
    public async Task Get_returns_202_while_the_review_is_pending()
    {
        var review = StoreReview(ReviewStatus.Pending);

        var response = await _client.GetAsync($"/review/{review.Id}");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pending", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("book").ValueKind);
    }

    [Fact]
    public async Task Get_returns_200_with_the_book_data_once_the_review_is_completed()
    {
        var review = StoreReview(ReviewStatus.Completed);

        var response = await _client.GetAsync($"/review/{review.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("completed", body.GetProperty("status").GetString());
        Assert.Equal("A classic.", body.GetProperty("review").GetString());

        var book = body.GetProperty("book");
        Assert.Equal("Pride and Prejudice", book.GetProperty("title").GetString());
        Assert.Equal("Austen, Jane", book.GetProperty("authors")[0].GetString());
        Assert.Equal("https://example.test/cover.jpg", book.GetProperty("coverUrl").GetString());
    }

    [Theory]
    [InlineData("/review/0198c0de-0000-7000-8000-000000000000")]
    [InlineData("/review/not-a-guid")]
    public async Task Get_of_an_unknown_review_is_not_found(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_updates_the_text_and_the_score_only()
    {
        var review = StoreReview(ReviewStatus.Completed);

        var response = await _client.PutAsJsonAsync($"/review/{review.Id}", new { review = " Even better. ", score = 10 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Even better.", body.GetProperty("review").GetString());
        Assert.Equal(10, body.GetProperty("score").GetInt32());
        Assert.Equal("completed", body.GetProperty("status").GetString());
        Assert.Equal("Pride and Prejudice", body.GetProperty("book").GetProperty("title").GetString());

        var stored = await _factory.Reviews.GetAsync(review.Id);
        Assert.Equal("Even better.", stored!.Text);
        Assert.True(stored.UpdatedAt > review.UpdatedAt);
    }

    [Fact]
    public async Task Put_of_an_unknown_review_is_not_found()
    {
        var response = await _client.PutAsJsonAsync($"/review/{Guid.NewGuid()}", new { review = "Fine.", score = 5 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_removes_the_review()
    {
        var review = StoreReview(ReviewStatus.Pending);

        var response = await _client.DeleteAsync($"/review/{review.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await _factory.Reviews.GetAsync(review.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/review/{review.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_of_an_unknown_review_is_not_found()
    {
        var response = await _client.DeleteAsync($"/review/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private Review StoreReview(ReviewStatus status)
    {
        var createdAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var review = Review.CreatePending("1342", "A classic.", 9, createdAt) with
        {
            Status = status,
            Book = status == ReviewStatus.Completed ? PrideAndPrejudice : null,
        };

        _factory.Reviews.Store(review);

        return review;
    }

    private Task<HttpResponseMessage> PostJsonAsync(string url, string json) =>
        _client.PostAsync(url, JsonContent(json));

    private static StringContent JsonContent(string json) => new(json, Encoding.UTF8, "application/json");
}
