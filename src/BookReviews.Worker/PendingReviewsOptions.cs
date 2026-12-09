namespace BookReviews.Worker;

public sealed class PendingReviewsOptions
{
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Only reviews older than this are picked up: younger ones are probably
    /// still on their normal way through the queue.
    /// </summary>
    public TimeSpan MinAge { get; init; } = TimeSpan.FromMinutes(1);

    public int BatchSize { get; init; } = 50;
}
