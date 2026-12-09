using BookReviews.Core.Books;
using Microsoft.Extensions.Logging;

namespace BookReviews.Core.Reviews;

public sealed partial class ReviewProcessor(
    IReviewRepository reviews,
    IBookCatalog books,
    TimeProvider timeProvider,
    ReviewProcessorOptions options,
    ILogger<ReviewProcessor> logger)
{
    public async Task ProcessAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        var review = await reviews.GetAsync(reviewId, cancellationToken);

        // The review was deleted, or the same message arrived twice: nothing left to do.
        if (review is null || review.Status != ReviewStatus.Pending)
        {
            LogSkipped(reviewId);

            return;
        }

        Book? book;
        try
        {
            book = await FindBookAsync(review.BookId, cancellationToken);
        }
        catch (BookCatalogUnavailableException ex)
        {
            LogCatalogUnavailable(ex, reviewId, options.MaxAttempts);
            await reviews.FailAsync(reviewId, ReviewClock.Now(timeProvider), cancellationToken);

            return;
        }

        if (book is null)
        {
            LogBookNotFound(reviewId, review.BookId);
            await reviews.FailAsync(reviewId, ReviewClock.Now(timeProvider), cancellationToken);

            return;
        }

        await reviews.CompleteAsync(reviewId, book, ReviewClock.Now(timeProvider), cancellationToken);
        LogCompleted(reviewId);
    }

    private async Task<Book?> FindBookAsync(string bookId, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await books.GetByIdAsync(bookId, cancellationToken);
            }
            catch (BookCatalogUnavailableException) when (attempt < options.MaxAttempts)
            {
                // Wait a little longer after each failure: 5s, 10s, ...
                var delay = options.RetryDelay * attempt;
                LogRetry(bookId, attempt, delay);

                await Task.Delay(delay, timeProvider, cancellationToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Review {ReviewId} completed")]
    private partial void LogCompleted(Guid reviewId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Review {ReviewId} skipped: deleted or already processed")]
    private partial void LogSkipped(Guid reviewId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Review {ReviewId} failed: book {BookId} not found")]
    private partial void LogBookNotFound(Guid reviewId, string bookId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Book catalog unavailable for book {BookId} (attempt {Attempt}); trying again in {Delay}")]
    private partial void LogRetry(string bookId, int attempt, TimeSpan delay);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Review {ReviewId} failed: book catalog unavailable after {Attempts} attempts")]
    private partial void LogCatalogUnavailable(Exception exception, Guid reviewId, int attempts);
}
