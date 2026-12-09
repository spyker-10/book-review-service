namespace BookReviews.Core.Reviews;

public sealed class ReviewServiceOptions
{
    /// <summary>
    /// How long submitting a review waits for the catalog to confirm that the book exists.
    /// Kept short: the caller is waiting for the answer.
    /// </summary>
    public TimeSpan BookCheckTimeout { get; init; } = TimeSpan.FromSeconds(10);
}
