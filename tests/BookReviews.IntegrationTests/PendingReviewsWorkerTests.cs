using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Tests.Shared;
using BookReviews.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BookReviews.IntegrationTests;

public sealed class PendingReviewsWorkerTests : IAsyncLifetime
{
    private static readonly TimeSpan MinAge = TimeSpan.FromMinutes(1);

    private readonly InMemoryReviewRepository _reviews = new();
    private readonly FakeBookCatalog _books = new();
    private ServiceProvider _services = null!;
    private IHostedService _worker = null!;

    public Task InitializeAsync()
    {
        _books.Books.Add(new Book("1342", "Pride and Prejudice", ["Austen, Jane"], ["en"], [], null));

        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IReviewRepository>(_reviews)
            .AddSingleton<IBookCatalog>(_books)
            .AddSingleton(TimeProvider.System)
            .AddSingleton(new ReviewProcessorOptions { RetryDelay = TimeSpan.Zero })
            .AddScoped<ReviewProcessor>()

            .AddSingleton(new PendingReviewsOptions { Interval = TimeSpan.FromMilliseconds(50), MinAge = MinAge })
            .AddHostedService<PendingReviewsWorker>()
            .BuildServiceProvider();

        _worker = _services.GetRequiredService<IHostedService>();

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _worker.StopAsync(CancellationToken.None);
        await _services.DisposeAsync();
    }

    [Fact]
    public async Task A_review_left_pending_is_completed_without_any_message_in_the_queue()
    {
        var review = StorePending("1342", age: TimeSpan.FromMinutes(5));

        await _worker.StartAsync(CancellationToken.None);

        var stored = await WaitUntilProcessedAsync(review.Id);
        Assert.Equal(ReviewStatus.Completed, stored.Status);
        Assert.Equal("Pride and Prejudice", stored.Book!.Title);
    }

    private Review StorePending(string bookId, TimeSpan age)
    {
        var review = Review.CreatePending(bookId, "A classic.", 9, DateTimeOffset.UtcNow - age);
        _reviews.Store(review);

        return review;
    }

    private async Task<Review> WaitUntilProcessedAsync(Guid reviewId)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var review = await _reviews.GetAsync(reviewId);
            if (review is not null && review.Status != ReviewStatus.Pending)
            {
                return review;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        throw new TimeoutException($"Review {reviewId} is still pending.");
    }
}
