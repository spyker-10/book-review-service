using BookReviews.Core.Books;

namespace BookReviews.Api.Dtos;

public sealed record BookResponse(
    string Id,
    string Title,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Languages,
    string? CoverUrl)
{
    public static BookResponse From(Book book) =>
        new(book.Id, book.Title, book.Authors, book.Languages, book.CoverUrl);
}
