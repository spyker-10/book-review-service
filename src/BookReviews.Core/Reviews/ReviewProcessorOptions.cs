namespace BookReviews.Core.Reviews;

public sealed class ReviewProcessorOptions
{
    public int MaxAttempts { get; init; } = 3;

    /// <summary>The wait before the second attempt; each following wait is longer by the same amount.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);
}
