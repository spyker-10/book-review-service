using BookReviews.Infrastructure.Messaging;
using Testcontainers.RabbitMq;

namespace BookReviews.IntegrationTests.Messaging;

public sealed class RabbitMqFixture : IAsyncLifetime
{
    private const string Username = "user";
    private const string Password = "password";

    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:3.13.0-management")
        .WithUsername(Username)
        .WithPassword(Password)
        .Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>Connection settings with a queue of its own, so that tests do not read each other's messages.</summary>
    public RabbitMqOptions CreateOptions() => new()
    {
        Host = _container.Hostname,
        Port = _container.GetMappedPublicPort(5672),
        Username = Username,
        Password = Password,
        QueueName = $"reviews-{Guid.NewGuid():N}",
    };
}
