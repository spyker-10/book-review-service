namespace BookReviews.Core.Reviews;

public interface IReviewQueue
{
    Task PublishAsync(Guid reviewId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the queue until <paramref name="cancellationToken"/> is cancelled, calling
    /// <paramref name="handler"/> for each review. A review leaves the queue when the handler
    /// completes; when the handler throws, the review goes back in the queue.
    /// </summary>
    Task ConsumeAsync(Func<Guid, CancellationToken, Task> handler, CancellationToken cancellationToken);
}
