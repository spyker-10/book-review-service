using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace BookReviews.UnitTests.Reviews;

public sealed class ReviewProcessorTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    private static readonly Book Pride = new(
        "1342",
        "Pride and Prejudice",
        ["Austen, Jane"],
        ["en"],
        ["Love stories"],
        "https://example.test/cover.jpg");

    private readonly InMemoryReviewRepository _reviews = new();
    private readonly FakeBookCatalog _books = new();
    private readonly FakeTimeProvider _time = new(CreatedAt);
    private readonly ReviewProcessor _processor;

    public ReviewProcessorTests()
    {
        _books.Books.Add(Pride);
        _processor = new ReviewProcessor(
            _reviews,
            _books,
            _time,

            // No wait between the attempts, so the tests do not have to move the clock.
            new ReviewProcessorOptions { MaxAttempts = 3, RetryDelay = TimeSpan.Zero },
            NullLogger<ReviewProcessor>.Instance);
    }

    [Fact]
    public async Task A_pending_review_is_completed_with_the_data_of_its_book()
    {
        var review = StorePending("1342");
        _time.Advance(TimeSpan.FromSeconds(30));

        await _processor.ProcessAsync(review.Id);

        var stored = await _reviews.GetAsync(review.Id);
        Assert.Equal(ReviewStatus.Completed, stored!.Status);
        Assert.Same(Pride, stored.Book);
        Assert.Equal(CreatedAt.AddSeconds(30), stored.UpdatedAt);
        Assert.Equal(review.Text, stored.Text);
        Assert.Equal(review.Score, stored.Score);
    }

    [Fact]
    public async Task A_review_whose_book_does_not_exist_is_marked_as_failed()
    {
        var review = StorePending("999");

        await _processor.ProcessAsync(review.Id);

        var stored = await _reviews.GetAsync(review.Id);
        Assert.Equal(ReviewStatus.Failed, stored!.Status);
        Assert.Null(stored.Book);
    }

    [Fact]
    public async Task A_review_already_processed_is_left_alone_when_its_message_arrives_twice()
    {
        var review = StorePending("1342");
        await _processor.ProcessAsync(review.Id);
        var afterFirstMessage = await _reviews.GetAsync(review.Id);

        _time.Advance(TimeSpan.FromMinutes(1));
        await _processor.ProcessAsync(review.Id);

        Assert.Equal(afterFirstMessage, await _reviews.GetAsync(review.Id));
        Assert.Equal(1, _books.GetByIdCalls);
    }

    [Fact]
    public async Task The_review_is_marked_as_failed_when_the_catalog_stays_unavailable()
    {
        var review = StorePending("1342");
        _books.IsUnavailable = true;

        await _processor.ProcessAsync(review.Id);

        Assert.Equal(ReviewStatus.Failed, (await _reviews.GetAsync(review.Id))!.Status);
        Assert.Equal(3, _books.GetByIdCalls);
    }

    private Review StorePending(string bookId)
    {
        var review = Review.CreatePending(bookId, "A classic.", 9, CreatedAt);
        _reviews.Store(review);

        return review;
    }
}
