using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Infrastructure.Caching;
using BookReviews.Infrastructure.Messaging;
using BookReviews.Infrastructure.OpenLibrary;
using BookReviews.Infrastructure.Persistence;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using StackExchange.Redis;

namespace BookReviews.Infrastructure;

public static class DependencyInjection
{
    private const string DefaultOpenLibraryBaseUrl = "https://openlibrary.org/";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        AddBookCatalog(services, configuration);

        services.AddSingleton(_ => new MySqlDataSource(
            configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("The connection string 'Database' is not configured.")));
        services.AddSingleton<IReviewRepository, ReviewRepository>();

        services.AddSingleton(
            configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions());
        services.AddSingleton<IReviewQueue, RabbitMqReviewQueue>();

        return services;
    }

    private static void AddBookCatalog(IServiceCollection services, IConfiguration configuration)
    {
        var openLibraryBaseUrl = configuration["OpenLibrary:BaseUrl"] ?? DefaultOpenLibraryBaseUrl;

        services
            .AddHttpClient<OpenLibraryClient>(client =>
            {
                client.BaseAddress = new Uri(openLibraryBaseUrl);

                // Open Library asks automated clients to say who they are.
                client.DefaultRequestHeaders.UserAgent.ParseAdd("BookReviewService/1.0");
            })

            // Standard settings: 10 seconds for each attempt, 30 in total, a retry after
            // a failure, and a pause in the calls when the catalog keeps failing.
            .AddStandardResilienceHandler();

        var cacheOptions = configuration.GetSection(BookCacheOptions.SectionName).Get<BookCacheOptions>() ?? new();

        if (!cacheOptions.Enabled)
        {
            services.AddTransient<IBookCatalog>(provider => provider.GetRequiredService<OpenLibraryClient>());

            return;
        }

        var redis = ConfigurationOptions.Parse(
            configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException(
                "The book cache is enabled but the connection string 'Redis' is not configured."));

        // Fail fast: when Redis is down the catalog is called directly, so waiting long helps nobody.
        redis.AbortOnConnectFail = false;
        redis.ConnectTimeout = 1000;
        redis.SyncTimeout = 1000;
        redis.AsyncTimeout = 1000;

        services.AddStackExchangeRedisCache(options =>
        {
            options.ConfigurationOptions = redis;
            options.InstanceName = "bookreviews:";
        });

        services.AddSingleton(cacheOptions);
        services.AddTransient<IBookCatalog>(provider => new CachedBookCatalog(
            provider.GetRequiredService<OpenLibraryClient>(),
            provider.GetRequiredService<IDistributedCache>(),
            provider.GetRequiredService<BookCacheOptions>(),
            provider.GetRequiredService<ILogger<CachedBookCatalog>>()));
    }
}
