using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Messaging.Transports.RabbitMq;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Testcontainers.RabbitMq;

namespace DucDang.Platform.Integration.Tests;

/// <summary>
/// Real RabbitMQ container tests for health checks, topology pre-declaration, scoped prefix skipping,
/// and ephemeral fanout broadcast delivery.
/// </summary>
public sealed class RabbitMqMessagingContainerTests : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management-alpine")
        .Build();

    public Task InitializeAsync() => _rabbitMq.StartAsync();

    public Task DisposeAsync() => _rabbitMq.DisposeAsync().AsTask();

    [Fact]
    public async Task RabbitMqAdapter_HealthCheck_PreDeclare_AndBroadcastFanout_Succeed()
    {
        var cs = _rabbitMq.GetConnectionString();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RabbitMq"] = cs,
                ["Messaging:Transport:PreDeclareTopologyOnStartup"] = "true"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        await using var sp = services.BuildServiceProvider();

        var adapter = new RabbitMqTransportAdapter();
        var health = await adapter.CreateHealthCheck(sp).CheckHealthAsync(new HealthCheckContext());
        health.Status.Should().Be(HealthStatus.Healthy);

        var descriptor = new LogicalChannelDescriptor(
            typeof(SampleBroadcastEvent),
            "platform.it.sample",
            LogicalDeliveryMode.Broadcast,
            PublisherRule.SpecificService,
            "it-service",
            RequiresPartitionKey: false);
        await adapter.PreDeclareTopologyAsync([descriptor], config);

        var tcs1 = new TaskCompletionSource<SampleBroadcastEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tcs2 = new TaskCompletionSource<SampleBroadcastEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var port1 = new RabbitMqEphemeralFanoutBroadcastPort(config);
        await using var port2 = new RabbitMqEphemeralFanoutBroadcastPort(config);
        using var sub1 = port1.Subscribe<SampleBroadcastEvent>("platform.it.fanout", (evt, _) =>
        {
            tcs1.TrySetResult(evt);
            return Task.CompletedTask;
        });
        using var sub2 = port2.Subscribe<SampleBroadcastEvent>("platform.it.fanout", (evt, _) =>
        {
            tcs2.TrySetResult(evt);
            return Task.CompletedTask;
        });

        await Task.Delay(500);
        await port1.BroadcastAsync("platform.it.fanout", new SampleBroadcastEvent(Guid.NewGuid(), "hello"));

        var received1 = await tcs1.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var received2 = await tcs2.Task.WaitAsync(TimeSpan.FromSeconds(10));
        received1.Message.Should().Be("hello");
        received2.Message.Should().Be("hello");
    }

    public sealed record SampleBroadcastEvent(Guid EventId, string Message) : IIntegrationEvent
    {
        public DateTimeOffset OccurredOnUtc { get; init; } = DateTimeOffset.UtcNow;
        public string CorrelationId { get; init; } = Guid.NewGuid().ToString("N");
    }
}
