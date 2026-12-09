namespace BookReviews.Core.Books;

public sealed record Book(
    string Id,
    string Title,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Subjects,
    string? CoverUrl);
