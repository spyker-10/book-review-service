using System.Text.Json;
using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using Dapper;
using MySqlConnector;

namespace BookReviews.Infrastructure.Persistence;

public sealed class ReviewRepository(MySqlDataSource dataSource) : IReviewRepository
{
    private const string InsertSql = """
        INSERT INTO reviews (id, book_id, review_text, score, status, created_at, updated_at)
        VALUES (@Id, @BookId, @Text, @Score, @Status, @CreatedAt, @UpdatedAt)
        """;

    private const string SelectSql = """
        SELECT id             AS Id,
               book_id        AS BookId,
               review_text    AS Text,
               score          AS Score,
               status         AS Status,
               book_title     AS BookTitle,
               book_authors   AS BookAuthors,
               book_languages AS BookLanguages,
               book_subjects  AS BookSubjects,
               book_cover_url AS BookCoverUrl,
               created_at     AS CreatedAt,
               updated_at     AS UpdatedAt
        FROM reviews
        WHERE id = @Id
        """;

    private const string SelectPendingIdsSql = """
        SELECT id
        FROM reviews
        WHERE status = 'Pending' AND created_at < @CreatedBefore
        ORDER BY created_at
        LIMIT @Limit
        """;

    private const string UpdateContentSql = """
        UPDATE reviews
        SET review_text = @Text, score = @Score, updated_at = @UpdatedAt
        WHERE id = @Id
        """;

    // "AND status = 'Pending'": a review is completed or failed only once,
    // even if the same message is processed twice.
    private const string CompleteSql = """
        UPDATE reviews
        SET status = 'Completed',
            book_title = @Title,
            book_authors = @Authors,
            book_languages = @Languages,
            book_subjects = @Subjects,
            book_cover_url = @CoverUrl,
            updated_at = @UpdatedAt
        WHERE id = @Id AND status = 'Pending'
        """;

    private const string FailSql = """
        UPDATE reviews
        SET status = 'Failed', updated_at = @UpdatedAt
        WHERE id = @Id AND status = 'Pending'
        """;

    private const string DeleteSql = "DELETE FROM reviews WHERE id = @Id";

    public async Task AddAsync(Review review, CancellationToken cancellationToken = default)
    {
        var parameters = new
        {
            Id = review.Id.ToString(),
            review.BookId,
            review.Text,
            review.Score,
            Status = review.Status.ToString(),
            CreatedAt = review.CreatedAt.UtcDateTime,
            UpdatedAt = review.UpdatedAt.UtcDateTime,
        };

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(InsertSql, parameters, cancellationToken: cancellationToken));
    }

    public async Task<Review?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<ReviewRow>(
            new CommandDefinition(SelectSql, new { Id = id.ToString() }, cancellationToken: cancellationToken));

        return row?.ToReview();
    }

    public async Task<IReadOnlyList<Guid>> GetPendingIdsAsync(
        DateTimeOffset createdBefore,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var parameters = new { CreatedBefore = createdBefore.UtcDateTime, Limit = limit };

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var ids = await connection.QueryAsync<Guid>(
            new CommandDefinition(SelectPendingIdsSql, parameters, cancellationToken: cancellationToken));

        return ids.ToList();
    }

    public async Task<bool> UpdateContentAsync(
        Guid id,
        string text,
        int score,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        var parameters = new { Id = id.ToString(), Text = text, Score = score, UpdatedAt = updatedAt.UtcDateTime };

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            new CommandDefinition(UpdateContentSql, parameters, cancellationToken: cancellationToken));

        return rows > 0;
    }

    public async Task<bool> CompleteAsync(
        Guid id,
        Book book,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        var parameters = new
        {
            Id = id.ToString(),
            book.Title,

            Authors = JsonSerializer.Serialize(book.Authors),
            Languages = JsonSerializer.Serialize(book.Languages),
            Subjects = JsonSerializer.Serialize(book.Subjects),
            book.CoverUrl,
            UpdatedAt = updatedAt.UtcDateTime,
        };

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            new CommandDefinition(CompleteSql, parameters, cancellationToken: cancellationToken));

        return rows > 0;
    }

    public async Task<bool> FailAsync(Guid id, DateTimeOffset updatedAt, CancellationToken cancellationToken = default)
    {
        var parameters = new { Id = id.ToString(), UpdatedAt = updatedAt.UtcDateTime };

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            new CommandDefinition(FailSql, parameters, cancellationToken: cancellationToken));

        return rows > 0;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            new CommandDefinition(DeleteSql, new { Id = id.ToString() }, cancellationToken: cancellationToken));

        return rows > 0;
    }

    private sealed class ReviewRow
    {
        // The driver reads CHAR(36) columns as Guid.
        public Guid Id { get; set; }

        public string BookId { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;

        public int Score { get; set; }

        public string Status { get; set; } = string.Empty;

        public string? BookTitle { get; set; }

        public string? BookAuthors { get; set; }

        public string? BookLanguages { get; set; }

        public string? BookSubjects { get; set; }

        public string? BookCoverUrl { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        public Review ToReview()
        {
            var status = Enum.Parse<ReviewStatus>(Status);

            var book = status == ReviewStatus.Completed
                ? new Book(
                    BookId,
                    BookTitle ?? string.Empty,
                    ReadList(BookAuthors),
                    ReadList(BookLanguages),
                    ReadList(BookSubjects),
                    BookCoverUrl)
                : null;

            return new Review(Id, BookId, Text, Score, status, book, AsUtc(CreatedAt), AsUtc(UpdatedAt));
        }

        private static List<string> ReadList(string? json) =>
            json is null ? [] : JsonSerializer.Deserialize<List<string>>(json) ?? [];

        // DATETIME columns carry no offset: every timestamp is stored in UTC.
        private static DateTimeOffset AsUtc(DateTime value) =>
            new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }
}
