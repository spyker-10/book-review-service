using BookReviews.Core.Books;

namespace BookReviews.Tests.Shared;

internal sealed class FakeBookCatalog : IBookCatalog
{
    public List<Book> Books { get; } = [];

    public bool IsUnavailable { get; set; }

    public string? LastQuery { get; private set; }

    public int SearchCalls { get; private set; }

    public int GetByIdCalls { get; private set; }

    public Task<BookSearchResult> SearchAsync(
        string query,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        SearchCalls++;
        ThrowIfUnavailable();
        LastQuery = query;

        var matches = Books.Where(book => book.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        return Task.FromResult(new BookSearchResult(matches.Count, false, page == 1 ? matches : []));
    }

    public Task<Book?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        GetByIdCalls++;
        ThrowIfUnavailable();

        return Task.FromResult(Books.FirstOrDefault(book => book.Id == id));
    }

    private void ThrowIfUnavailable()
    {
        if (IsUnavailable)
        {
            throw new BookCatalogUnavailableException();
        }
    }
}
