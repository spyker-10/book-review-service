namespace BookReviews.Core.Books;

public sealed class BookCatalogUnavailableException : Exception
{
    public BookCatalogUnavailableException()
        : base("The book catalog is currently unavailable.")
    {
    }

    public BookCatalogUnavailableException(string message)
        : base(message)
    {
    }

    public BookCatalogUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
