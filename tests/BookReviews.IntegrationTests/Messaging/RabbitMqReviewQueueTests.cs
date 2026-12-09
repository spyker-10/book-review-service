using System.Collections.Concurrent;
using System.Text;
using BookReviews.Infrastructure.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;

namespace BookReviews.IntegrationTests.Messaging;

public sealed class RabbitMqReviewQueueTests(RabbitMqFixture rabbit) : IClassFixture<RabbitMqFixture>, IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly CancellationTokenSource _stopping = new();
    private readonly RabbitMqOptions _options = rabbit.CreateOptions();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _stopping.CancelAsync();
        _stopping.Dispose();
    }

    [Fact]
    public async Task A_published_review_reaches_the_consumer_of_another_process()
    {
        await using var api = CreateQueue();
        await using var worker = CreateQueue();
        var received = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reviewId = Guid.NewGuid();

        var consuming = worker.ConsumeAsync(
            (id, _) =>
            {
                received.TrySetResult(id);

                return Task.CompletedTask;
            },
            _stopping.Token);

        await api.PublishAsync(reviewId);

        Assert.Equal(reviewId, await received.Task.WaitAsync(Patience));
        Assert.False(consuming.IsCompleted);
    }

    [Fact]
    public async Task A_review_whose_processing_throws_is_delivered_again()
    {
        await using var queue = CreateQueue();
        var reviewId = Guid.NewGuid();
        var deliveries = 0;
        var deliveredTwice = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = queue.ConsumeAsync(
            (_, _) =>
            {
                if (Interlocked.Increment(ref deliveries) == 1)
                {
                    throw new InvalidOperationException("database down");
                }

                deliveredTwice.TrySetResult();

                return Task.CompletedTask;
            },
            _stopping.Token);

        await queue.PublishAsync(reviewId);

        await deliveredTwice.Task.WaitAsync(Patience);
        Assert.Equal(2, deliveries);
    }

    private RabbitMqReviewQueue CreateQueue() => new(_options, NullLogger<RabbitMqReviewQueue>.Instance);

    private async Task PublishRawAsync(string body)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.Host,
            Port = _options.Port,
            UserName = _options.Username,
            Password = _options.Password,
        };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(_options.QueueName, durable: true, exclusive: false, autoDelete: false);
        await channel.BasicPublishAsync(string.Empty, _options.QueueName, Encoding.UTF8.GetBytes(body));
    }
}
