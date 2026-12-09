using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using BookReviews.Core.Books;
using Polly;

namespace BookReviews.Infrastructure.OpenLibrary;

public sealed class OpenLibraryClient(HttpClient httpClient) : IBookCatalog
{
    private const int PageSize = 32;

    // A popular book has hundreds of subjects: the first ones are enough to describe it.
    private const int MaxSubjects = 10;

    // Only the fields we use: the full answer is many times larger.
    private const string Fields = "key,title,author_name,language,subject,cover_i";

    private const string WorkKeyPrefix = "/works/";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<BookSearchResult> SearchAsync(
        string query,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(query, page, PageSize, cancellationToken);
        var books = ToBooks(response);

        var hasNextPage = response.Start + books.Count < response.NumFound;

        return new BookSearchResult(response.NumFound, hasNextPage, books);
    }

    public async Task<Book?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!IsWorkId(id))
        {
            return null;
        }

        // The search gives a book with its authors and languages in one call;
        // the page of the single book would need more calls for the same data.
        var response = await SendAsync($"key:{WorkKeyPrefix}{id}", 1, 1, cancellationToken);

        return ToBooks(response).FirstOrDefault();
    }

    // Open Library ids of books look like "OL85892W": anything else cannot match a book.
    private static bool IsWorkId(string id) =>
        id.Length > 3
        && id.StartsWith("OL", StringComparison.Ordinal)
        && id.EndsWith('W')
        && id[2..^1].All(char.IsAsciiDigit);

    private async Task<SearchResponse> SendAsync(string query, int page, int limit, CancellationToken cancellationToken)
    {
        var uri = new Uri(
            string.Create(
                CultureInfo.InvariantCulture,
                $"search.json?q={Uri.EscapeDataString(query)}&page={page}&limit={limit}&fields={Fields}"),
            UriKind.Relative);

        try
        {
            using var response = await httpClient.GetAsync(uri, cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<SearchResponse>(JsonOptions, cancellationToken)
                ?? new SearchResponse(0, 0, null);
        }
        catch (Exception ex) when (IsCatalogFailure(ex, cancellationToken))
        {
            throw new BookCatalogUnavailableException("The book catalog is currently unavailable.", ex);
        }
    }

    private static bool IsCatalogFailure(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        HttpRequestException or JsonException or ExecutionRejectedException => true,

        // A cancellation not requested by the caller is an HTTP timeout.
        OperationCanceledException => !cancellationToken.IsCancellationRequested,
        _ => false,
    };

    private static List<Book> ToBooks(SearchResponse response) =>
        response.Docs?
            .Where(doc => doc.Key is not null && doc.Key.StartsWith(WorkKeyPrefix, StringComparison.Ordinal))
            .Select(ToBook)
            .ToList() ?? [];

    private static Book ToBook(SearchDoc doc) => new(
        doc.Key![WorkKeyPrefix.Length..],
        doc.Title ?? string.Empty,
        doc.AuthorName ?? [],
        doc.Language ?? [],
        doc.Subject?.Take(MaxSubjects).ToList() ?? [],
        doc.CoverI is null
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"https://covers.openlibrary.org/b/id/{doc.CoverI}-M.jpg"));

    private sealed record SearchResponse(int NumFound, int Start, List<SearchDoc>? Docs);

    private sealed record SearchDoc(
        string? Key,
        string? Title,
        List<string>? AuthorName,
        List<string>? Language,
        List<string>? Subject,
        long? CoverI);
}
