using BookReviews.Core.Books;

namespace BookReviews.Core.Reviews;

public interface IReviewRepository
{
    Task AddAsync(Review review, CancellationToken cancellationToken = default);

    Task<Review?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetPendingIdsAsync(
        DateTimeOffset createdBefore,
        int limit,
        CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when no review has the given id.</returns>
    Task<bool> UpdateContentAsync(
        Guid id,
        string text,
        int score,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the review does not exist or is no longer pending.</returns>
    Task<bool> CompleteAsync(Guid id, Book book, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the review does not exist or is no longer pending.</returns>
    Task<bool> FailAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when no review has the given id.</returns>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
