using BookReviews.Core.Reviews;

namespace BookReviews.Worker;

/// <summary>
/// Safety net for the queue: at regular intervals looks in the database for reviews
/// left pending (their message was never queued, or was lost) and processes them.
/// </summary>
public sealed partial class PendingReviewsWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    PendingReviewsOptions options,
    ILogger<PendingReviewsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Interval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogCheckFailed(ex);
            }
        }
    }

    private async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var reviews = scope.ServiceProvider.GetRequiredService<IReviewRepository>();
        var processor = scope.ServiceProvider.GetRequiredService<ReviewProcessor>();

        var createdBefore = timeProvider.GetUtcNow() - options.MinAge;
        var reviewIds = await reviews.GetPendingIdsAsync(createdBefore, options.BatchSize, cancellationToken);

        foreach (var reviewId in reviewIds)
        {
            LogPickedUp(reviewId);

            // The same code that handles the messages of the queue. If the queue delivers
            // this review in the meantime, only the first of the two changes its status.
            await processor.ProcessAsync(reviewId, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Review {ReviewId} found pending in the database")]
    private partial void LogPickedUp(Guid reviewId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Checking the database for pending reviews failed")]
    private partial void LogCheckFailed(Exception exception);
}
