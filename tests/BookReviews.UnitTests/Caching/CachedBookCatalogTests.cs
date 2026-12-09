using System.Text;
using BookReviews.Core.Books;
using BookReviews.Infrastructure.Caching;
using BookReviews.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;

namespace BookReviews.UnitTests.Caching;

public sealed class CachedBookCatalogTests
{
    private static readonly Book Pride = new(
        "1342",
        "Pride and Prejudice",
        ["Austen, Jane"],
        ["en"],
        ["Love stories"],
        "https://example.test/pride.jpg");

    private static readonly Book Persuasion = new("105", "Persuasion and pride", ["Austen, Jane"], ["en"], [], null);

    private readonly FakeBookCatalog _inner = new();
    private readonly FakeDistributedCache _cache = new();
    private readonly CachedBookCatalog _catalog;

    public CachedBookCatalogTests()
    {
        _inner.Books.AddRange([Pride, Persuasion]);
        _catalog = new CachedBookCatalog(
            _inner,
            _cache,
            new BookCacheOptions { Enabled = true, BookTtlHours = 24, SearchTtlMinutes = 10 },
            NullLogger<CachedBookCatalog>.Instance);
    }

    [Fact]
    public async Task A_book_is_fetched_from_the_catalog_once_and_then_served_from_the_cache()
    {
        var first = await _catalog.GetByIdAsync("1342");
        var second = await _catalog.GetByIdAsync("1342");

        AssertSameBook(Pride, first);
        AssertSameBook(Pride, second);
        Assert.Equal(1, _inner.GetByIdCalls);
        Assert.Equal(TimeSpan.FromHours(24), _cache.Lifetimes["book:1342"]);
    }

    [Fact]
    public async Task When_the_cache_is_down_the_catalog_is_used_directly()
    {
        _cache.IsDown = true;

        AssertSameBook(Pride, await _catalog.GetByIdAsync("1342"));
        Assert.Equal(2, (await _catalog.SearchAsync("pride")).Books.Count);
        Assert.Equal(1, _inner.GetByIdCalls);
        Assert.Equal(1, _inner.SearchCalls);
    }

    // Book is a record, but its lists compare by reference: compare the content.
    private static void AssertSameBook(Book expected, Book? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Authors, actual.Authors);
        Assert.Equal(expected.Languages, actual.Languages);
        Assert.Equal(expected.Subjects, actual.Subjects);
        Assert.Equal(expected.CoverUrl, actual.CoverUrl);
    }
}
