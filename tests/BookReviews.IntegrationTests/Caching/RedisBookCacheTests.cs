using BookReviews.Core.Books;
using BookReviews.Infrastructure.Caching;
using BookReviews.Tests.Shared;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Testcontainers.Redis;

namespace BookReviews.IntegrationTests.Caching;

public sealed class RedisBookCacheTests : IAsyncLifetime
{
    private static readonly Book Pride = new(
        "1342",
        "Pride and Prejudice — Città, 日本語",
        ["Austen, Jane"],
        ["en"],
        ["Love stories", "Sisters -- Fiction"],
        "https://example.test/pride.jpg");

    private readonly RedisContainer _redis = new RedisBuilder("redis:7.4-alpine").Build();
    private readonly FakeBookCatalog _inner = new();
    private RedisCache _cache = null!;

    public async Task InitializeAsync()
    {
        await _redis.StartAsync();
        _inner.Books.Add(Pride);
        _cache = new RedisCache(Options.Create(new RedisCacheOptions
        {
            Configuration = _redis.GetConnectionString(),
            InstanceName = "bookreviews:",
        }));
    }

    public async Task DisposeAsync()
    {
        _cache.Dispose();
        await _redis.DisposeAsync();
    }

    [Fact]
    public async Task A_book_survives_the_round_trip_through_redis()
    {
        await CreateCatalog().GetByIdAsync("1342");

        // A second instance, as another process (the worker) would have.
        var book = await CreateCatalog().GetByIdAsync("1342");

        Assert.Equal(1, _inner.GetByIdCalls);
        Assert.NotNull(book);
        Assert.Equal(Pride.Title, book.Title);
        Assert.Equal(Pride.Authors, book.Authors);
        Assert.Equal(Pride.Subjects, book.Subjects);
        Assert.Equal(Pride.CoverUrl, book.CoverUrl);
    }

    private CachedBookCatalog CreateCatalog(BookCacheOptions? options = null) => new(
        _inner,
        _cache,
        options ?? new BookCacheOptions { Enabled = true },
        NullLogger<CachedBookCatalog>.Instance);
}
