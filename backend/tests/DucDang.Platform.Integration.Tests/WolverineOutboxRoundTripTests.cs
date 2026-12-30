using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Messaging;
using DucDang.Platform.Primitives.Application;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace DucDang.Platform.Integration.Tests;

/// <summary>
/// End-to-end durable PostgreSQL outbox + RabbitMQ publish/consume test via
/// <see cref="WolverineConventions.AddPlatformMessaging"/>.
/// </summary>
public sealed class WolverineOutboxRoundTripTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());
    }

    public async Task DisposeAsync()
    {
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbitMq.DisposeAsync().AsTask());
    }

    [Fact]
    public async Task AddPlatformMessaging_DurablePostgresOutbox_PublishesAndConsumesViaRabbitMq()
    {
        var catalog = new RoundTripCatalog();
        PlatformTopologyRegistry.Current = new RoundTripTopologyCatalog();

        var received = new TaskCompletionSource<OutboxRoundTripEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = Host.CreateDefaultBuilder()
            .UseEnvironment("Testing")
            .ConfigureAppConfiguration(cfg => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _postgres.GetConnectionString(),
                ["ConnectionStrings:RabbitMq"] = _rabbitMq.GetConnectionString(),
                ["Messaging:FastDurabilityPolling"] = "true"
            }))
            .ConfigureServices((_, services) =>
            {
                services.AddSingleton(received);
                services.AddSingleton<ILogicalChannelCatalog>(catalog);
                services.AddOptions<PlatformHostOptions>().Configure(o => o.ServiceName = "it-outbox");
            });

        var builtConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _postgres.GetConnectionString(),
                ["ConnectionStrings:RabbitMq"] = _rabbitMq.GetConnectionString(),
                ["Messaging:FastDurabilityPolling"] = "true"
            })
            .Build();

        host.AddPlatformMessaging(
            "it-outbox",
            "it_outbox",
            builtConfig,
            new OutboxTestEnv(),
            routes =>
            {
                routes.UsePostgresqlEfCoreDurability();
                routes.PublishCataloged<OutboxRoundTripEvent>();
                routes.SubscribeCataloged<OutboxRoundTripEvent>(useDurableInbox: true);
            },
            typeof(OutboxRoundTripHandler).Assembly);

        using var app = host.Build();
        await app.StartAsync();

        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IEventBus>();
            await bus.PublishAsync(new OutboxRoundTripEvent(Guid.NewGuid(), "outbox-ok"));

            var evt = await received.Task.WaitAsync(TimeSpan.FromSeconds(15));
            evt.Payload.Should().Be("outbox-ok");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    public sealed record OutboxRoundTripEvent(Guid EventId, string Payload) : IIntegrationEvent
    {
        public DateTimeOffset OccurredOnUtc { get; init; } = DateTimeOffset.UtcNow;
        public string CorrelationId { get; init; } = Guid.NewGuid().ToString("N");
    }

    public sealed class OutboxRoundTripHandler(TaskCompletionSource<OutboxRoundTripEvent> received)
    {
        public Task Handle(OutboxRoundTripEvent message)
        {
            received.TrySetResult(message);
            return Task.CompletedTask;
        }
    }

    private sealed class RoundTripCatalog : ILogicalChannelCatalog
    {
        private static readonly LogicalChannelDescriptor s_descriptor = new(
            typeof(OutboxRoundTripEvent),
            "platform.it.outbox.roundtrip",
            LogicalDeliveryMode.CompetingConsumer,
            PublisherRule.SpecificService,
            "it-outbox",
            RequiresPartitionKey: false);

        public IReadOnlyCollection<LogicalChannelDescriptor> AllChannels => [s_descriptor];

        public bool TryGetChannel(Type eventType, out LogicalChannelDescriptor descriptor)
        {
            descriptor = s_descriptor;
            return eventType == typeof(OutboxRoundTripEvent);
        }

        public bool TryGetChannelByTypeName(string messageTypeName, out LogicalChannelDescriptor descriptor)
        {
            descriptor = s_descriptor;
            return string.Equals(messageTypeName, nameof(OutboxRoundTripEvent), StringComparison.Ordinal)
                || string.Equals(messageTypeName, typeof(OutboxRoundTripEvent).FullName, StringComparison.Ordinal);
        }

        public bool IsAuthorizedPublisher(LogicalChannelDescriptor descriptor, string? sourceService, string consumingService) => true;
    }

        private sealed class RoundTripTopologyCatalog : IPlatformTopologyCatalog
    {
        private static readonly LogicalChannelDescriptor s_desc = new(
            typeof(OutboxRoundTripEvent),
            "platform.it.outbox.roundtrip",
            LogicalDeliveryMode.CompetingConsumer,
            PublisherRule.SpecificService,
            "it-outbox",
            RequiresPartitionKey: false);

        public string RuntimeInvalidationTopicPattern => "{service}.runtime-invalidated";
        public IReadOnlyCollection<LogicalChannelDescriptor> LogicalEvents => [s_desc];
        public string GetRuntimeInvalidationTopic(string serviceName) => $"{serviceName}.runtime-invalidated";
        public string GetDurableQueueName(string serviceName, string topicName) => $"{serviceName}.{topicName}";
        public bool TryGetLogicalChannel(Type eventType, out LogicalChannelDescriptor? descriptor)
        {
            descriptor = eventType == typeof(OutboxRoundTripEvent) ? s_desc : null;
            return descriptor is not null;
        }
        public bool TryGetLogicalChannelByMessageType(string? messageType, out LogicalChannelDescriptor? descriptor)
        {
            var match = string.Equals(messageType, nameof(OutboxRoundTripEvent), StringComparison.Ordinal)
                || string.Equals(messageType, typeof(OutboxRoundTripEvent).FullName, StringComparison.Ordinal);
            descriptor = match ? s_desc : null;
            return match;
        }
        public bool IsKnownCatalogMessageType(string? messageType) => TryGetLogicalChannelByMessageType(messageType, out _);
    }

    private sealed class OutboxTestEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "it-outbox";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
