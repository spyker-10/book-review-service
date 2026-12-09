using System.Globalization;
using System.Text.Json;
using BookReviews.Core.Books;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace BookReviews.Infrastructure.Caching;

/// <summary>
/// Caches the answers of another <see cref="IBookCatalog"/>. The cache is an optimisation only:
/// when it cannot be read or written the call falls through to the inner catalog.
/// </summary>
public sealed partial class CachedBookCatalog(
    IBookCatalog inner,
    IDistributedCache cache,
    BookCacheOptions options,
    ILogger<CachedBookCatalog> logger) : IBookCatalog
{
    private readonly DistributedCacheEntryOptions _bookEntry = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(options.BookTtlHours),
    };

    private readonly DistributedCacheEntryOptions _searchEntry = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(options.SearchTtlMinutes),
    };

    public async Task<BookSearchResult> SearchAsync(
        string query,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var key = SearchKey(query, page);

        var (cacheAvailable, cached) = await ReadAsync<BookSearchResult>(key, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var result = await inner.SearchAsync(query, page, cancellationToken);

        if (cacheAvailable && await WriteAsync(key, result, _searchEntry, cancellationToken))
        {
            // A search is usually followed by a review of one of its results:
            // keeping each book spares the lookup by id that would come next.
            foreach (var book in result.Books)
            {
                if (!await WriteAsync(BookKey(book.Id), book, _bookEntry, cancellationToken))
                {
                    break;
                }
            }
        }

        return result;
    }

    public async Task<Book?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var (cacheAvailable, cached) = await ReadAsync<Book>(BookKey(id), cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var book = await inner.GetByIdAsync(id, cancellationToken);

        // Missing books are not cached: the lookup is cheap and the id comes straight from the user.
        if (cacheAvailable && book is not null)
        {
            await WriteAsync(BookKey(book.Id), book, _bookEntry, cancellationToken);
        }

        return book;
    }

    private static string BookKey(string id) => $"book:{id.Trim()}";

    // The page comes before the query so that a query containing ':' cannot be mistaken for another key.
    private static string SearchKey(string query, int page) =>
        string.Create(CultureInfo.InvariantCulture, $"search:{page}:{query.Trim().ToUpperInvariant()}");

    private async Task<(bool CacheAvailable, T? Value)> ReadAsync<T>(string key, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            var json = await cache.GetStringAsync(key, cancellationToken);

            return (true, json is null ? null : JsonSerializer.Deserialize<T>(json));
        }
        catch (JsonException ex)
        {
            LogCacheFailure(ex, "read", key);

            return (true, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCacheFailure(ex, "read", key);

            return (false, null);
        }
    }

    private async Task<bool> WriteAsync<T>(
        string key,
        T value,
        DistributedCacheEntryOptions entry,
        CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetStringAsync(key, JsonSerializer.Serialize(value), entry, cancellationToken);

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCacheFailure(ex, "write", key);

            return false;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Book cache {Operation} failed for key {Key}; using the catalog directly")]
    private partial void LogCacheFailure(Exception exception, string operation, string key);
}
