namespace BookReviews.Core.Books;

/// <param name="Count">How many books match the search in total, across all pages.</param>
public sealed record BookSearchResult(int Count, bool HasNextPage, IReadOnlyList<Book> Books);
