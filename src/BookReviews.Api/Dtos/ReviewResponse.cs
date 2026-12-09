using BookReviews.Core.Books;
using BookReviews.Core.Reviews;

namespace BookReviews.Api.Dtos;

/// <param name="Book">Book data, present once the review is completed.</param>
public sealed record ReviewResponse(
    Guid Id,
    string BookId,
    string Review,
    int Score,
    ReviewStatus Status,
    ReviewBookResponse? Book,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static ReviewResponse From(Review review) => new(
        review.Id,
        review.BookId,
        review.Text,
        review.Score,
        review.Status,
        review.Book is null ? null : ReviewBookResponse.From(review.Book),
        review.CreatedAt,
        review.UpdatedAt);
}

public sealed record ReviewBookResponse(
    string Title,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Subjects,
    string? CoverUrl)
{
    public static ReviewBookResponse From(Book book) =>
        new(book.Title, book.Authors, book.Languages, book.Subjects, book.CoverUrl);
}
