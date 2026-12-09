using BookReviews.Core.Books;

namespace BookReviews.Core.Reviews;

/// <param name="Book">The book data, available once the review is <see cref="ReviewStatus.Completed"/>.</param>
public sealed record Review(
    Guid Id,
    string BookId,
    string Text,
    int Score,
    ReviewStatus Status,
    Book? Book,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static Review CreatePending(string bookId, string text, int score, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bookId);

        return new Review(
            Guid.CreateVersion7(now),
            bookId,
            ReviewRules.NormalizeText(text, score),
            score,
            ReviewStatus.Pending,
            Book: null,
            CreatedAt: now,
            UpdatedAt: now);
    }
}
