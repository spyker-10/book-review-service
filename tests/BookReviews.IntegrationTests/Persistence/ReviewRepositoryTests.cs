using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Infrastructure.Persistence;
using Dapper;
using MySqlConnector;

namespace BookReviews.IntegrationTests.Persistence;

public sealed class ReviewRepositoryTests(MariaDbFixture database) : IClassFixture<MariaDbFixture>
{
    // DATETIME(6) keeps microseconds: use timestamps that survive the round trip unchanged.
    private static readonly DateTimeOffset CreatedAt = new(2026, 1, 15, 10, 0, 0, 123, 456, TimeSpan.Zero);

    private readonly ReviewRepository _repository = new(database.DataSource);

    [Fact]
    public async Task A_stored_review_is_read_back_unchanged()
    {
        var review = Review.CreatePending("1342", "Città, naïve, 日本語, 📚\nsecond line", 9, CreatedAt);

        await _repository.AddAsync(review);

        Assert.Equal(review, await _repository.GetAsync(review.Id));
    }

    [Fact]
    public async Task GetPendingIdsAsync_returns_the_old_pending_reviews_oldest_first()
    {
        // Timestamps of their own, far from the ones of the other tests sharing the database.
        var start = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var book = new Book("1342", "Pride and Prejudice", [], [], [], null);

        var oldest = Review.CreatePending("1342", "A classic.", 9, start);
        var older = Review.CreatePending("1342", "A classic.", 9, start.AddMinutes(1));
        var completed = Review.CreatePending("1342", "A classic.", 9, start.AddMinutes(2));
        var failed = Review.CreatePending("1342", "A classic.", 9, start.AddMinutes(3));
        var recent = Review.CreatePending("1342", "A classic.", 9, start.AddMinutes(10));

        foreach (var review in new[] { recent, older, failed, oldest, completed })
        {
            await _repository.AddAsync(review);
        }

        await _repository.CompleteAsync(completed.Id, book, start.AddMinutes(4));
        await _repository.FailAsync(failed.Id, start.AddMinutes(4));

        var ids = await _repository.GetPendingIdsAsync(createdBefore: start.AddMinutes(5), limit: 10);
        Assert.Equal([oldest.Id, older.Id], ids);

        var onlyOne = await _repository.GetPendingIdsAsync(createdBefore: start.AddMinutes(5), limit: 1);
        Assert.Equal([oldest.Id], onlyOne);
    }

    [Fact]
    public async Task A_review_is_completed_or_failed_only_once()
    {
        var book = new Book("1342", "Pride and Prejudice", [], [], [], null);
        var review = Review.CreatePending("1342", "A classic.", 9, CreatedAt);
        await _repository.AddAsync(review);

        Assert.True(await _repository.CompleteAsync(review.Id, book, CreatedAt.AddSeconds(1)));

        Assert.False(await _repository.CompleteAsync(review.Id, book with { Title = "Changed" }, CreatedAt.AddSeconds(2)));
        Assert.False(await _repository.FailAsync(review.Id, CreatedAt.AddSeconds(2)));

        var stored = await _repository.GetAsync(review.Id);
        Assert.Equal(ReviewStatus.Completed, stored!.Status);
        Assert.Equal("Pride and Prejudice", stored.Book!.Title);
        Assert.Equal(CreatedAt.AddSeconds(1), stored.UpdatedAt);
    }
}
