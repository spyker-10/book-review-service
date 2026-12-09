namespace BookReviews.Infrastructure.Caching;

public sealed class BookCacheOptions
{
    public const string SectionName = "BookCache";

    /// <summary>When false the catalog is always called directly and no Redis is needed.</summary>
    public bool Enabled { get; set; }

    public double BookTtlHours { get; set; } = 24;

    public double SearchTtlMinutes { get; set; } = 10;
}
