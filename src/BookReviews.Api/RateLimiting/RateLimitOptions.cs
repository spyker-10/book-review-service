namespace BookReviews.Api.RateLimiting;

/// <summary>How many requests one client (one IP address) may send in a minute.</summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    public int SearchPerMinute { get; init; } = 30;

    public int ReviewsPerMinute { get; init; } = 20;
}
