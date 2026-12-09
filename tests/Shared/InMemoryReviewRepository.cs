using System.Collections.Concurrent;
using BookReviews.Core.Books;
using BookReviews.Core.Reviews;

namespace BookReviews.Tests.Shared;

internal sealed class InMemoryReviewRepository : IReviewRepository
{
    private readonly ConcurrentDictionary<Guid, Review> _reviews = new();

    public int Count => _reviews.Count;

    /// <summary>Stores a review in any state, to arrange a test.</summary>
    public void Store(Review review) => _reviews[review.Id] = review;

    public Task AddAsync(Review review, CancellationToken cancellationToken = default)
    {
        if (!_reviews.TryAdd(review.Id, review))
        {
            throw new InvalidOperationException($"Review {review.Id} already exists.");
        }

        return Task.CompletedTask;
    }

    public Task<Review?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_reviews.GetValueOrDefault(id));

    public Task<IReadOnlyList<Guid>> GetPendingIdsAsync(
        DateTimeOffset createdBefore,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> ids = _reviews.Values
            .Where(review => review.Status == ReviewStatus.Pending && review.CreatedAt < createdBefore)
            .OrderBy(review => review.CreatedAt)
            .Take(limit)
            .Select(review => review.Id)
            .ToList();

        return Task.FromResult(ids);
    }

    public Task<bool> UpdateContentAsync(
        Guid id,
        string text,
        int score,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (!_reviews.TryGetValue(id, out var review))
        {
            return Task.FromResult(false);
        }

        _reviews[id] = review with { Text = text, Score = score, UpdatedAt = updatedAt };

        return Task.FromResult(true);
    }

    public Task<bool> CompleteAsync(
        Guid id,
        Book book,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (!_reviews.TryGetValue(id, out var review) || review.Status != ReviewStatus.Pending)
        {
            return Task.FromResult(false);
        }

        _reviews[id] = review with { Status = ReviewStatus.Completed, Book = book, UpdatedAt = updatedAt };

        return Task.FromResult(true);
    }

    public Task<bool> FailAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken = default)
    {
        if (!_reviews.TryGetValue(id, out var review) || review.Status != ReviewStatus.Pending)
        {
            return Task.FromResult(false);
        }

        _reviews[id] = review with { Status = ReviewStatus.Failed, UpdatedAt = updatedAt };

        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_reviews.TryRemove(id, out _));
}
