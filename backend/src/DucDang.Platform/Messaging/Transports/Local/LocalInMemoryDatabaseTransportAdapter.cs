using DucDang.Platform.Primitives.Application.Messaging;
using System.Collections.Concurrent;
using System.Reflection;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Wolverine;

namespace DucDang.Platform.Messaging.Transports.Local;

/// <summary>
/// Local in-memory / per-service PostgreSQL outbox-inbox implementation of <see cref="IMessageTransportAdapter"/>
/// for deterministic automated tests and single-host co-hosted deployments (<c>BR-055-07</c>, <c>FR-055-12</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class LocalInMemoryDatabaseTransportAdapter : IMessageTransportAdapter
{
    private static readonly MethodInfo s_configurePublishMethod = typeof(LocalInMemoryDatabaseTransportAdapter)
        .GetMethod(nameof(ConfigurePublishGeneric), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly ConcurrentDictionary<string, HashSet<string>> _subscribersByTopic = new(StringComparer.Ordinal);
    private readonly Lock _sync = new();

    /// <inheritdoc />
    public string ProviderName => BrokerTransportOptions.ProviderLocal;

    /// <inheritdoc />
    public void ConfigureTransport(
        WolverineOptions options,
        BrokerTransportOptions transportOptions,
        IReadOnlyCollection<LogicalChannelDescriptor> catalog,
        string serviceName,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(transportOptions);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentNullException.ThrowIfNull(configuration);

        foreach (var descriptor in catalog)
        {
            if (descriptor.PublisherRule == PublisherRule.SpecificService &&
                string.Equals(descriptor.PublisherService, serviceName, StringComparison.Ordinal))
            {
                ConfigurePublish(options, descriptor);
            }
        }
    }

    /// <inheritdoc />
    public void ConfigurePublish(WolverineOptions options, LogicalChannelDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(descriptor);

        var generic = s_configurePublishMethod.MakeGenericMethod(descriptor.EventType);
        generic.Invoke(null, [options, descriptor, this]);
    }

    private static void ConfigurePublishGeneric<TEvent>(
        WolverineOptions options,
        LogicalChannelDescriptor descriptor,
        LocalInMemoryDatabaseTransportAdapter adapter)
        where TEvent : class, IIntegrationEvent
    {
        List<string> targetQueues;
        lock (adapter._sync)
        {
            targetQueues = adapter._subscribersByTopic.TryGetValue(descriptor.TopicName, out var queues)
                ? [.. queues]
                : [PlatformTopologyRegistry.Current.GetDurableQueueName(descriptor.PublisherService ?? "self", descriptor.TopicName)];
        }

        foreach (var queueName in targetQueues)
        {
            options.PublishMessage<TEvent>().ToLocalQueue(queueName);
        }
    }

    /// <inheritdoc />
    public string ConfigureSubscription(
        WolverineOptions options,
        LogicalChannelDescriptor descriptor,
        string serviceName,
        bool useDurableInbox)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var queueName = PlatformTopologyRegistry.Current.GetDurableQueueName(serviceName, descriptor.TopicName);
        lock (_sync)
        {
            var set = _subscribersByTopic.GetOrAdd(descriptor.TopicName, _ => new HashSet<string>(StringComparer.Ordinal));
            set.Add(queueName);
        }

        var localQueue = options.LocalQueue(queueName);
        if (useDurableInbox)
        {
            localQueue.UseDurableInbox();
        }

        return queueName;
    }

    /// <inheritdoc />
    public Task PreDeclareTopologyAsync(
        IReadOnlyCollection<LogicalChannelDescriptor> catalog,
        IConfiguration configuration,
        CancellationToken ct = default) => Task.CompletedTask;

    /// <inheritdoc />
    public IHealthCheck CreateHealthCheck(IServiceProvider serviceProvider) =>
        new LocalTransportHealthCheck();

    private sealed class LocalTransportHealthCheck : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(HealthCheckResult.Healthy("Local transport adapter is active."));
    }
}
