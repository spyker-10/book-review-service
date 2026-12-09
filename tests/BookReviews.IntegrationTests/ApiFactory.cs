using BookReviews.Core.Books;
using BookReviews.Core.Reviews;
using BookReviews.Tests.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BookReviews.IntegrationTests;

/// <summary>
/// Runs the real API in memory, with the external book catalog and the database replaced by fakes.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    internal FakeBookCatalog BookCatalog { get; } = new();

    internal InMemoryReviewRepository Reviews { get; } = new();

    internal FakeReviewQueue ReviewQueue { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IBookCatalog>();
            services.AddSingleton<IBookCatalog>(BookCatalog);

            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(Reviews);

            services.RemoveAll<IReviewQueue>();
            services.AddSingleton<IReviewQueue>(ReviewQueue);
        });
    }
}
