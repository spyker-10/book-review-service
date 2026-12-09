using BookReviews.Core.Books;

namespace BookReviews.Api.Dtos;

/// <summary>One page of a book search.</summary>
/// <param name="Count">How many books match the search in total, across all pages.</param>
/// <param name="Page">The page returned, starting from 1.</param>
/// <param name="HasNextPage">Whether there are more books after this page.</param>
/// <param name="Results">The books of this page.</param>
public sealed record BookSearchResponse(int Count, int Page, bool HasNextPage, IReadOnlyList<BookResponse> Results)
{
    public static BookSearchResponse From(BookSearchResult result, int page) =>
        new(result.Count, page, result.HasNextPage, result.Books.Select(BookResponse.From).ToList());
}
