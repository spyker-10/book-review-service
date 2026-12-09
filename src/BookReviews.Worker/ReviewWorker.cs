using BookReviews.Core.Reviews;

namespace BookReviews.Worker;

public sealed partial class ReviewWorker(
    IReviewQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ReviewWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await queue.ConsumeAsync(ProcessAsync, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The queue cannot be reached (for example RabbitMQ is still starting):
                // wait and connect again, instead of letting the error stop the whole worker.
                LogQueueUnavailable(ex, RetryDelay);

                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }

    private async Task ProcessAsync(Guid reviewId, CancellationToken cancellationToken)
    {
        // A new scope for each message, like a web request has: its services
        // (the HTTP client of the book catalog among them) are created and released per message.
        await using var scope = scopeFactory.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<ReviewProcessor>();

        await processor.ProcessAsync(reviewId, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Review worker started")]
    private partial void LogStarted();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The review queue cannot be reached; trying again in {Delay}")]
    private partial void LogQueueUnavailable(Exception exception, TimeSpan delay);
}
