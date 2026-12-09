using System.Text.Json;
using BookReviews.Core.Reviews;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BookReviews.Infrastructure.Messaging;

/// <summary>The review queue on RabbitMQ. One instance, and one connection, per process.</summary>
public sealed partial class RabbitMqReviewQueue(RabbitMqOptions options, ILogger<RabbitMqReviewQueue> logger)
    : IReviewQueue, IAsyncDisposable
{
    private static readonly TimeSpan RequeueDelay = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;

    public async Task PublishAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        // With confirmations on, the publish below completes only when RabbitMQ has stored the message.
        var confirmations = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await OpenChannelAsync(confirmations, cancellationToken);

        var body = JsonSerializer.SerializeToUtf8Bytes(new ReviewMessage(reviewId));

        // Persistent: the message survives a restart of RabbitMQ.
        var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: options.QueueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    public async Task ConsumeAsync(Func<Guid, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        await using var channel = await OpenChannelAsync(null, cancellationToken);

        // One message at a time: the next one is delivered only after the current one is acknowledged.
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, handler, cancellationToken);

        // autoAck off: a message leaves the queue only when we acknowledge it.
        await channel.BasicConsumeAsync(options.QueueName, autoAck: false, consumer, cancellationToken);

        // Messages arrive through the event above: stay here until the application stops.
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _connectionLock.Dispose();
    }

    private async Task HandleAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        Func<Guid, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        var reviewId = ReadReviewId(delivery.Body);
        if (reviewId is null)
        {
            // A message we cannot read will never become readable: drop it.
            LogUnreadableMessage();
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);

            return;
        }

        try
        {
            await handler(reviewId.Value, cancellationToken);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Something unexpected (for example the database is down): try again later.
            LogHandlerFailed(ex, reviewId.Value);

            await Task.Delay(RequeueDelay, cancellationToken);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
        }
    }

    private static Guid? ReadReviewId(ReadOnlyMemory<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<ReviewMessage>(body.Span)?.ReviewId;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<IChannel> OpenChannelAsync(CreateChannelOptions? channelOptions, CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);

        // Durable: the queue survives a restart of RabbitMQ. Declaring an existing queue does nothing.
        await channel.QueueDeclareAsync(
            queue: options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        return channel;
    }

    /// <summary>Connects on first use; the lock stops two callers from connecting at the same time.</summary>
    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is null)
            {
                var factory = new ConnectionFactory
                {
                    HostName = options.Host,
                    Port = options.Port,
                    UserName = options.Username,
                    Password = options.Password,
                };

                _connection = await factory.CreateConnectionAsync(cancellationToken);
            }

            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unreadable message dropped from the review queue")]
    private partial void LogUnreadableMessage();

    [LoggerMessage(Level = LogLevel.Error, Message = "Processing review {ReviewId} failed; it goes back in the queue")]
    private partial void LogHandlerFailed(Exception exception, Guid reviewId);

    private sealed record ReviewMessage(Guid ReviewId);
}
