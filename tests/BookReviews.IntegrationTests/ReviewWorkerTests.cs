using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Tests.Shared;
using BookReviews.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BookReviews.IntegrationTests;

public sealed class ReviewWorkerTests : IAsyncLifetime
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly InMemoryReviewRepository _reviews = new();
    private readonly FakeBookCatalog _books = new();
    private readonly FakeReviewQueue _queue = new();
    private ServiceProvider _services = null!;
    private IHostedService _worker = null!;

    public async Task InitializeAsync()
    {
        _books.Books.Add(new Book("1342", "Pride and Prejudice", ["Austen, Jane"], ["en"], [], null));

        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IReviewRepository>(_reviews)
            .AddSingleton<IBookCatalog>(_books)
            .AddSingleton<IReviewQueue>(_queue)
            .AddSingleton(TimeProvider.System)
            .AddSingleton(new ReviewProcessorOptions { RetryDelay = TimeSpan.Zero })
            .AddScoped<ReviewProcessor>()
            .AddHostedService<ReviewWorker>()
            .BuildServiceProvider();

        _worker = _services.GetRequiredService<IHostedService>();
        await _worker.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _worker.StopAsync(CancellationToken.None);
        await _services.DisposeAsync();
    }

    [Fact]
    public async Task A_review_taken_from_the_queue_is_completed_with_its_book()
    {
        var review = Review.CreatePending("1342", "A classic.", 9, CreatedAt);
        _reviews.Store(review);

        await _queue.DeliverAsync(review.Id);

        var stored = await _reviews.GetAsync(review.Id);
        Assert.Equal(ReviewStatus.Completed, stored!.Status);
        Assert.Equal("Pride and Prejudice", stored.Book!.Title);
    }
}
