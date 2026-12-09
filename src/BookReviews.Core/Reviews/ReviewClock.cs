namespace BookReviews.Core.Reviews;

internal static class ReviewClock
{
    /// <summary>
    /// The current time in whole microseconds, the precision of the database,
    /// so that a timestamp reads the same before and after it is stored.
    /// </summary>
    public static DateTimeOffset Now(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();

        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
