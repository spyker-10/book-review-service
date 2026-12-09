using System.Text.Json;
using System.Text.Json.Serialization;
using BookReviews.Api.ErrorHandling;
using BookReviews.Api.RateLimiting;
using BookReviews.Core.Reviews;
using BookReviews.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers(options =>
    {
        // Report validation errors under the JSON field names ("score"), not the C# ones ("Score").
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));


builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BookCatalogUnavailableExceptionHandler>();
builder.Services.AddApiRateLimiting(builder.Configuration);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.TryAddSingleton(TimeProvider.System);

builder.Services.AddSingleton(new ReviewServiceOptions
{
    BookCheckTimeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Reviews:BookCheckTimeoutSeconds", 10)),
});
builder.Services.AddScoped<ReviewService>();

var app = builder.Build();

// error middleware
app.UseExceptionHandler();

// Applies the limits declared on the endpoints 
app.UseRateLimiter();

app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Book Reviews API"));
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
