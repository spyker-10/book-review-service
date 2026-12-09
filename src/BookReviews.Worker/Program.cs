using BookReviews.Core.Reviews;
using BookReviews.Infrastructure;
using BookReviews.Worker;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.TryAddSingleton(TimeProvider.System);

builder.Services.AddSingleton(new ReviewProcessorOptions());
builder.Services.AddScoped<ReviewProcessor>();
builder.Services.AddHostedService<ReviewWorker>();

// Safety net: picks up the reviews that never reached the queue.
builder.Services.AddSingleton(new PendingReviewsOptions());
builder.Services.AddHostedService<PendingReviewsWorker>();

var host = builder.Build();
host.Run();
