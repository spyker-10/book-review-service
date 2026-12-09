using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace BookReviews.UnitTests.Reviews;

public sealed class ReviewServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan BookCheckTimeout = TimeSpan.FromSeconds(10);

    private readonly InMemoryReviewRepository _reviews = new();
    private readonly FakeBookCatalog _books = new();
    private readonly FakeReviewQueue _queue = new();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly ReviewService _service;

    public ReviewServiceTests()
    {
        _books.Books.Add(new Book("1342", "Pride and Prejudice", ["Austen, Jane"], ["en"], [], null));
        _service = new ReviewService(
            _reviews,
            _books,
            _queue,
            _time,
            new ReviewServiceOptions { BookCheckTimeout = BookCheckTimeout },
            NullLogger<ReviewService>.Instance);
    }

    [Fact]
    public async Task CreateAsync_puts_the_review_in_the_queue()
    {
        var review = await _service.CreateAsync("1342", "A classic.", 9);

        Assert.Equal([review!.Id], _queue.Published);
    }

    [Fact]
    public async Task CreateAsync_keeps_the_review_pending_when_it_cannot_be_queued()
    {
        _queue.PublishFailure = new InvalidOperationException("queue down");

        var review = await _service.CreateAsync("1342", "A classic.", 9);

        Assert.NotNull(review);
        Assert.Equal(ReviewStatus.Pending, (await _reviews.GetAsync(review.Id))!.Status);
        Assert.Empty(_queue.Published);
    }

    [Fact]
    public async Task CreateAsync_returns_null_and_stores_nothing_when_the_book_does_not_exist()
    {
        var review = await _service.CreateAsync("999", "A classic.", 9);

        Assert.Null(review);
        Assert.Equal(0, _reviews.Count);
    }
}
