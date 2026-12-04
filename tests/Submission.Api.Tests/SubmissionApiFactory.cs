using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shared.Contracts.Events;
using Shared.Data;
using Submission.Api.Messaging;

namespace Submission.Api.Tests;

/// <summary>
/// Test host dùng EF Core InMemory thay cho PostgreSQL để kiểm thử Submission.Api độc lập.
/// </summary>
public sealed class SubmissionApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"detai15-test-{Guid.NewGuid()}";

    public RecordingSubmissionEventPublisher EventPublisher { get; } = new();

    public JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<ISubmissionEventPublisher>();
            services.AddSingleton<ISubmissionEventPublisher>(EventPublisher);
        });
    }

    public sealed class RecordingSubmissionEventPublisher : ISubmissionEventPublisher
    {
        public ConcurrentQueue<SubmissionSubmittedEvent> PublishedEvents { get; } = new();

        public Task PublishSubmissionSubmittedAsync(
            SubmissionSubmittedEvent message,
            CancellationToken cancellationToken = default)
        {
            PublishedEvents.Enqueue(message);
            return Task.CompletedTask;
        }
    }
}
