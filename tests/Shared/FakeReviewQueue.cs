using BookReviews.Core.Reviews;

namespace BookReviews.Tests.Shared;

internal sealed class FakeReviewQueue : IReviewQueue
{
    private readonly TaskCompletionSource<Func<Guid, CancellationToken, Task>> _handler =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<Guid> Published { get; } = [];

    /// <summary>When set, publishing throws this exception, as a broken queue would.</summary>
    public Exception? PublishFailure { get; set; }

    public Task PublishAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        if (PublishFailure is not null)
        {
            return Task.FromException(PublishFailure);
        }

        Published.Add(reviewId);

        return Task.CompletedTask;
    }

    public Task ConsumeAsync(Func<Guid, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        _handler.TrySetResult(handler);

        return Task.Delay(Timeout.Infinite, cancellationToken);
    }

    /// <summary>Hands a review to the consumer, as the queue would, waiting for it to start reading first.</summary>
    public async Task DeliverAsync(Guid reviewId)
    {
        var handler = await _handler.Task.WaitAsync(TimeSpan.FromSeconds(10));

        await handler(reviewId, CancellationToken.None);
    }
}
