using BookReviews.Core.Books;
using Microsoft.Extensions.Logging;

namespace BookReviews.Core.Reviews;

public sealed partial class ReviewService(
    IReviewRepository reviews,
    IBookCatalog books,
    IReviewQueue queue,
    TimeProvider timeProvider,
    ReviewServiceOptions options,
    ILogger<ReviewService> logger)
{
    /// <returns>The review, or <c>null</c> when the book does not exist in the catalog.</returns>
    public async Task<Review?> CreateAsync(
        string bookId,
        string text,
        int score,
        CancellationToken cancellationToken = default)
    {
        var book = await FindBookAsync(bookId.Trim(), cancellationToken);
        if (book is null)
        {
            return null;
        }

        var review = Review.CreatePending(book.Id, text, score, Now());
        await reviews.AddAsync(review, cancellationToken);

        try
        {
            await queue.PublishAsync(review.Id, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The review is already stored: it is not lost. The worker looks for the reviews
            // left pending at regular intervals and processes them without the queue.
            LogNotQueued(ex, review.Id);
        }

        return review;
    }

    public Task<Review?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        reviews.GetAsync(id, cancellationToken);

    /// <returns>The updated review, or <c>null</c> when no review has the given id.</returns>
    public async Task<Review?> UpdateAsync(
        Guid id,
        string text,
        int score,
        CancellationToken cancellationToken = default)
    {
        var normalizedText = ReviewRules.NormalizeText(text, score);

        var updated = await reviews.UpdateContentAsync(
            id,
            normalizedText,
            score,
            Now(),
            cancellationToken);

        return updated ? await reviews.GetAsync(id, cancellationToken) : null;
    }

    /// <returns><c>false</c> when no review has the given id.</returns>
    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        reviews.DeleteAsync(id, cancellationToken);

    private async Task<Book?> FindBookAsync(string bookId, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(options.BookCheckTimeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            return await books.GetByIdAsync(bookId, linked.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new BookCatalogUnavailableException("The book catalog did not answer in time.");
        }
    }

    private DateTimeOffset Now() => ReviewClock.Now(timeProvider);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Review {ReviewId} could not be queued; the worker will pick it up from the database")]
    private partial void LogNotQueued(Exception exception, Guid reviewId);
}
