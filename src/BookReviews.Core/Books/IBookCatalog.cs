namespace BookReviews.Core.Books;

/// <summary>
/// External source of book data. Implementations throw
/// <see cref="BookCatalogUnavailableException"/> when the source cannot be reached.
/// </summary>
public interface IBookCatalog
{
    Task<BookSearchResult> SearchAsync(string query, int page = 1, CancellationToken cancellationToken = default);

    /// <returns>The book, or <c>null</c> when no book has the given id.</returns>
    Task<Book?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
}
