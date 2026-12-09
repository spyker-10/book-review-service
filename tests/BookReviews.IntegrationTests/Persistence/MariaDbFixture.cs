using DotNet.Testcontainers.Builders;
using MySqlConnector;
using Testcontainers.MariaDb;

namespace BookReviews.IntegrationTests.Persistence;

public sealed class MariaDbFixture : IAsyncLifetime
{
    private readonly MariaDbContainer _container = new MariaDbBuilder("mariadb:11.3.2")
        .WithResourceMapping(
            FilePath.Of(Path.Combine(AppContext.BaseDirectory, "schema.sql")),
            DirectoryPath.Of("/docker-entrypoint-initdb.d/"))
        .Build();

    public MySqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        DataSource = new MySqlDataSource(_container.GetConnectionString());
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _container.DisposeAsync();
    }
}
